using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Catálogo: categorías (RF-06, RN-21), productos (RF-05), historial de precios (RF-07),
/// tipos de cliente y listas (RF-11, P-04) y ajuste por porcentaje (RF-10, P-03).
/// Todos consultan; solo el Dueño cambia (sección 7).
/// </summary>
public sealed class CatalogoService(
    IRepositorioCatalogo catalogo,
    IPlantillaCatalogo plantilla,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    ISesionActual sesion,
    IReloj reloj)
{
    private const string SoloDueno = "Solo el dueño puede cambiar el catálogo.";

    // ============ Consulta ============

    public async Task<CatalogoDto> ObtenerAsync(CancellationToken cancelacion = default)
    {
        var categorias = await catalogo.CategoriasAsync(cancelacion);
        var productos = await catalogo.ProductosAsync(cancelacion);
        var tipos = await catalogo.TiposClienteAsync(cancelacion);
        var listas = await catalogo.PreciosListaAsync(cancelacion);
        var clientesPorTipo = await catalogo.ClientesPorTipoAsync(cancelacion);

        var porProducto = listas.ToLookup(l => l.ProductoId);

        var productosDto = productos
            .OrderBy(p => p.Id)
            .Select(p =>
            {
                var deLista = porProducto[p.Id].ToDictionary(l => l.TipoClienteId, l => l.Precio);
                var porTipo = tipos.ToDictionary(
                    t => t.Id,
                    t => CalculadoraPrecio.PrecioPorUnidad(p.PrecioNormal, t, deLista.TryGetValue(t.Id, out var l) ? l : null, null));
                return new ProductoDto(p.Id, p.Nombre, p.CategoriaId, p.Unidad, p.PrecioNormal, p.Favorito, p.Activo, porTipo, deLista, p.CodigoBarras);
            })
            .ToList();

        var categoriasDto = categorias
            .OrderBy(c => c.Orden)
            .ThenBy(c => c.Id)
            .Select(c => new CategoriaDto(c.Id, c.Nombre, c.Orden, productos.Count(p => p.CategoriaId == c.Id)))
            .ToList();

        var tiposDto = tipos
            .OrderBy(t => t.Id)
            .Select(t => new TipoClienteDto(t.Id, t.Nombre, t.ModoPrecio, t.Porcentaje, clientesPorTipo.TryGetValue(t.Id, out var n) ? n : 0))
            .ToList();

        return new CatalogoDto(EsDueno(), categoriasDto, tiposDto, productosDto, await plantilla.PlantillaUsadaAsync(cancelacion));
    }

    public async Task<IReadOnlyList<HistorialPrecioDto>> HistorialAsync(int productoId, CancellationToken cancelacion = default)
    {
        var registros = await catalogo.HistorialAsync(productoId, cancelacion);
        return registros
            .Select(r => new HistorialPrecioDto(r.Historial.EsAlta, r.Historial.Anterior, r.Historial.Nuevo, reloj.ALocal(r.Historial.FechaUtc), r.NombreUsuario))
            .ToList();
    }

    // ============ Productos ============

    public async Task<Resultado<int>> GuardarProductoAsync(ProductoEdicion datos, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<int>("permiso.denegado", SoloDueno);
        }

        var usuarioId = sesion.UsuarioId!.Value;
        if (await catalogo.CategoriaAsync(datos.CategoriaId, cancelacion) is null)
        {
            return Resultado.Falla<int>("producto.sin-categoria", "Elige la categoría del producto.");
        }

        var productos = await catalogo.ProductosAsync(cancelacion);
        var nombre = datos.Nombre.Trim();

        // D-41: no se repiten nombres de producto, categoría ni tipo de cliente.
        if (productos.Any(p => p.Id != datos.Id && string.Equals(p.Nombre, nombre, StringComparison.CurrentCultureIgnoreCase)))
        {
            return Resultado.Falla<int>("producto.nombre-repetido", $"Ya hay un producto que se llama {nombre}. Usa otro nombre.");
        }

        Producto producto;
        if (datos.Id is { } id)
        {
            producto = productos.SingleOrDefault(p => p.Id == id)
                ?? throw new ArgumentException("El producto no existe.", nameof(datos));

            var renombrado = producto.Renombrar(nombre);
            if (renombrado.EsFalla)
            {
                return Resultado<int>.DesdeFalla(renombrado);
            }

            // D-100: el código va antes que la unidad, para que quitarlo y pasar a kilo en el mismo guardado funcione.
            var codigo = AsignarCodigo(producto, datos.CodigoBarras, productos);
            if (codigo.EsFalla)
            {
                return Resultado<int>.DesdeFalla(codigo);
            }

            if (producto.Unidad != datos.Unidad)
            {
                // D-40: se cambia aunque haya pedidos pendientes; cada renglón de pedido conserva la
                // cantidad con la unidad en que se capturó; al surtir se carga como se pidió (D-68).
                var unidad = producto.CambiarUnidad(datos.Unidad);
                if (unidad.EsFalla)
                {
                    return Resultado<int>.DesdeFalla(unidad);
                }
            }

            if (producto.PrecioNormal != datos.PrecioNormal)
            {
                var cambio = producto.CambiarPrecio(datos.PrecioNormal, usuarioId, reloj.AhoraUtc);
                if (cambio.EsFalla)
                {
                    return Resultado<int>.DesdeFalla(cambio);
                }

                catalogo.AgregarHistorial(cambio.Valor);
                bitacora.Registrar(AccionBitacora.CambioPrecio, $"{producto.Nombre}: {cambio.Valor.Anterior} → {cambio.Valor.Nuevo}");
            }

            producto.MoverACategoria(datos.CategoriaId);
        }
        else
        {
            var nuevo = Producto.Crear(nombre, datos.CategoriaId, datos.Unidad, datos.PrecioNormal);
            if (nuevo.EsFalla)
            {
                return Resultado<int>.DesdeFalla(nuevo);
            }

            producto = nuevo.Valor;
            var codigo = AsignarCodigo(producto, datos.CodigoBarras, productos);
            if (codigo.EsFalla)
            {
                return Resultado<int>.DesdeFalla(codigo);
            }

            catalogo.AgregarProducto(producto);
            catalogo.AgregarHistorial(producto.RegistrarAlta(usuarioId, reloj.AhoraUtc));
            bitacora.Registrar(AccionBitacora.CambioPrecio, $"Alta de {producto.Nombre}: {producto.PrecioNormal}");
        }

        producto.MarcarFavorito(datos.Favorito);
        if (datos.Activo)
        {
            var activo = producto.Activar();
            if (activo.EsFalla)
            {
                return Resultado<int>.DesdeFalla(activo);
            }
        }
        else
        {
            producto.Desactivar();
        }

        // El producto nuevo necesita su Id antes de guardar sus precios de lista.
        await unidadDeTrabajo.GuardarAsync(cancelacion);

        var listas = await GuardarPreciosListaAsync(producto, datos.PrecioLista, cancelacion);
        if (listas.EsFalla)
        {
            return Resultado<int>.DesdeFalla(listas);
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(producto.Id);
    }

    // ============ Código de barras (D-100) ============

    /// <summary>D-100: producto (activo o no) con ese código, o null. El escáner manda el código tal cual.</summary>
    public async Task<int?> BuscarPorCodigoAsync(string codigo, CancellationToken cancelacion = default)
    {
        var limpio = ValidadorCodigoBarras.Normalizar(codigo);
        if (limpio is null)
        {
            return null;
        }

        var productos = await catalogo.ProductosAsync(cancelacion);
        return productos.FirstOrDefault(p => string.Equals(p.CodigoBarras, limpio, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    /// <summary>
    /// D-100: cualquiera (Dueño o Cajero) asigna, cambia o quita el código de barras de un producto por pieza.
    /// El resto del producto sigue siendo solo del Dueño (sección 7). Queda en la bitácora.
    /// </summary>
    public async Task<Resultado> AsignarCodigoBarrasAsync(int productoId, string? codigo, CancellationToken cancelacion = default)
    {
        if (sesion.UsuarioId is null)
        {
            return Resultado.Falla("permiso.denegado", "Inicia sesión para asignar códigos de barras.");
        }

        var productos = await catalogo.ProductosAsync(cancelacion);
        var producto = productos.SingleOrDefault(p => p.Id == productoId)
            ?? throw new ArgumentException("El producto no existe.", nameof(productoId));

        var asignado = AsignarCodigo(producto, codigo, productos);
        if (asignado.EsFalla)
        {
            return asignado;
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    private Resultado AsignarCodigo(Producto producto, string? codigo, IReadOnlyList<Producto> productos)
    {
        var limpio = ValidadorCodigoBarras.Normalizar(codigo);
        var anterior = producto.CodigoBarras;
        if (string.Equals(anterior, limpio, StringComparison.Ordinal))
        {
            return Resultado.Exito();
        }

        if (limpio is not null
            && productos.FirstOrDefault(p => p != producto && string.Equals(p.CodigoBarras, limpio, StringComparison.OrdinalIgnoreCase)) is { } otro)
        {
            return Resultado.Falla("producto.codigo-repetido", $"El código {limpio} ya es de {otro.Nombre}. Quítaselo primero si te equivocaste de producto.");
        }

        var asignado = producto.AsignarCodigoBarras(limpio);
        if (asignado.EsFalla)
        {
            return asignado;
        }

        bitacora.Registrar(AccionBitacora.CodigoBarras, $"{producto.Nombre}: {anterior ?? "sin código"} → {limpio ?? "sin código"}");
        return Resultado.Exito();
    }

    private async Task<Resultado> GuardarPreciosListaAsync(Producto producto, IReadOnlyDictionary<int, Dinero?> precios, CancellationToken cancelacion)
    {
        var tipos = await catalogo.TiposClienteAsync(cancelacion);
        var actuales = (await catalogo.PreciosListaAsync(cancelacion)).Where(l => l.ProductoId == producto.Id).ToList();

        foreach (var (tipoId, precio) in precios)
        {
            var tipo = tipos.SingleOrDefault(t => t.Id == tipoId);
            if (tipo is not { ModoPrecio: ModoPrecio.ListaPropia })
            {
                continue;
            }

            var actual = actuales.SingleOrDefault(l => l.TipoClienteId == tipoId);
            if (precio is not { } nuevo)
            {
                // Sin precio en la lista: ese tipo cobra el precio normal (RN-01).
                if (actual is not null)
                {
                    catalogo.QuitarPrecioLista(actual);
                    bitacora.Registrar(AccionBitacora.CambioPrecio, $"{producto.Nombre} ({tipo.Nombre}): {actual.Precio} → precio normal");
                }

                continue;
            }

            if (!nuevo.EsPositivo)
            {
                return Resultado.Falla("lista.precio", $"El precio de {tipo.Nombre} debe ser mayor que $0.00, o déjalo vacío para usar el precio normal.");
            }

            if (actual is null)
            {
                catalogo.AgregarPrecioLista(new PrecioLista(tipoId, producto.Id, nuevo));
                bitacora.Registrar(AccionBitacora.CambioPrecio, $"{producto.Nombre} ({tipo.Nombre}): {nuevo}");
            }
            else if (actual.Precio != nuevo)
            {
                bitacora.Registrar(AccionBitacora.CambioPrecio, $"{producto.Nombre} ({tipo.Nombre}): {actual.Precio} → {nuevo}");
                actual.CambiarPrecio(nuevo);
            }
        }

        return Resultado.Exito();
    }

    // ============ Categorías ============

    public async Task<Resultado> CrearCategoriaAsync(string nombre, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var categorias = await catalogo.CategoriasAsync(cancelacion);
        if (NombreRepetido(categorias.Select(c => (c.Id, c.Nombre)), nombre, excepto: null))
        {
            return Resultado.Falla("categoria.nombre-repetido", $"Ya hay una categoría que se llama {nombre.Trim()}.");
        }

        var orden = categorias.Count == 0 ? 1 : categorias.Max(c => c.Orden) + 1;
        var nueva = Categoria.Crear(nombre, orden);
        if (nueva.EsFalla)
        {
            return nueva;
        }

        catalogo.AgregarCategoria(nueva.Valor);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public async Task<Resultado> RenombrarCategoriaAsync(int id, string nombre, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var categorias = await catalogo.CategoriasAsync(cancelacion);
        var categoria = categorias.SingleOrDefault(c => c.Id == id) ?? throw new ArgumentException("La categoría no existe.", nameof(id));
        if (NombreRepetido(categorias.Select(c => (c.Id, c.Nombre)), nombre, excepto: id))
        {
            return Resultado.Falla("categoria.nombre-repetido", $"Ya hay una categoría que se llama {nombre.Trim()}.");
        }

        var resultado = categoria.Renombrar(nombre);
        if (resultado.EsExito)
        {
            await unidadDeTrabajo.GuardarAsync(cancelacion);
        }

        return resultado;
    }

    /// <summary>Sube o baja una categoría un lugar (RF-06: el Dueño fija el orden de las pestañas).</summary>
    public async Task<Resultado> MoverCategoriaAsync(int id, int desplazamiento, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var ordenadas = (await catalogo.CategoriasAsync(cancelacion)).OrderBy(c => c.Orden).ThenBy(c => c.Id).ToList();
        var indice = ordenadas.FindIndex(c => c.Id == id);
        var destino = indice + desplazamiento;
        if (indice < 0 || destino < 0 || destino >= ordenadas.Count)
        {
            return Resultado.Exito();
        }

        (ordenadas[indice], ordenadas[destino]) = (ordenadas[destino], ordenadas[indice]);
        for (var i = 0; i < ordenadas.Count; i++)
        {
            ordenadas[i].CambiarOrden(i + 1);
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public async Task<Resultado> EliminarCategoriaAsync(int id, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var categoria = await catalogo.CategoriaAsync(id, cancelacion) ?? throw new ArgumentException("La categoría no existe.", nameof(id));
        var productos = (await catalogo.ProductosAsync(cancelacion)).Count(p => p.CategoriaId == id);

        // RN-21
        var puede = PoliticaCategoria.PuedeEliminarse(categoria, productos);
        if (puede.EsFalla)
        {
            return puede;
        }

        catalogo.QuitarCategoria(categoria);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    // ============ Tipos de cliente ============

    /// <summary>Alta o cambio de un tipo de cliente. P-04: solo afecta ventas nuevas.</summary>
    public async Task<Resultado> GuardarTipoClienteAsync(int? id, string nombre, ModoPrecio modo, Porcentaje? porcentaje, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var tipos = await catalogo.TiposClienteAsync(cancelacion);
        if (NombreRepetido(tipos.Select(t => (t.Id, t.Nombre)), nombre, id))
        {
            return Resultado.Falla("tipo-cliente.nombre-repetido", $"Ya hay un tipo de cliente que se llama {nombre.Trim()}.");
        }

        if (id is { } existente)
        {
            var tipo = tipos.SingleOrDefault(t => t.Id == existente) ?? throw new ArgumentException("El tipo no existe.", nameof(id));
            var antes = Describir(tipo);
            var cambio = tipo.Configurar(nombre, modo, porcentaje);
            if (cambio.EsFalla)
            {
                return cambio;
            }

            // D-42: los cambios de tipo de cliente se anotan como cambio de precio.
            bitacora.Registrar(AccionBitacora.CambioPrecio, $"Tipo de cliente {antes} → {Describir(tipo)}");
        }
        else
        {
            var nuevo = TipoCliente.Crear(nombre, modo, porcentaje);
            if (nuevo.EsFalla)
            {
                return nuevo;
            }

            catalogo.AgregarTipoCliente(nuevo.Valor);
            bitacora.Registrar(AccionBitacora.CambioPrecio, $"Nuevo tipo de cliente {Describir(nuevo.Valor)}");
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    // ============ Ajuste por porcentaje ============

    /// <summary>Vista previa del ajuste (prototipo 11e): precio normal antes y después, sin guardar nada.</summary>
    public async Task<Resultado<IReadOnlyList<VistaPreviaAjusteDto>>> PrevisualizarAjusteAsync(decimal porcentajeConSigno, int? categoriaId, CancellationToken cancelacion = default)
    {
        var productos = (await catalogo.ProductosAsync(cancelacion))
            .Where(p => p.TienePrecio && (categoriaId is null || p.CategoriaId == categoriaId))
            .OrderBy(p => p.Id)
            .ToList();

        var filas = new List<VistaPreviaAjusteDto>();
        foreach (var producto in productos)
        {
            var despues = AjustadorPrecios.AjustarPrecioNormal(producto.PrecioNormal, porcentajeConSigno);
            if (despues.EsFalla)
            {
                return Resultado<IReadOnlyList<VistaPreviaAjusteDto>>.DesdeFalla(despues);
            }

            filas.Add(new VistaPreviaAjusteDto(producto.Nombre, producto.Unidad, producto.PrecioNormal, despues.Valor));
        }

        return Resultado.Exito<IReadOnlyList<VistaPreviaAjusteDto>>(filas);
    }

    /// <summary>
    /// P-03: sube o baja el precio normal de los productos con precio (de una categoría, o de todos).
    /// Las listas propias y los precios especiales no cambian; los tipos en porcentaje se ajustan solos.
    /// </summary>
    /// <returns>Cuántos productos cambiaron.</returns>
    public async Task<Resultado<int>> AjustarPreciosAsync(decimal porcentajeConSigno, int? categoriaId, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<int>("permiso.denegado", SoloDueno);
        }

        if (porcentajeConSigno == 0m)
        {
            return Resultado.Falla<int>("ajuste.cero", "Escribe un porcentaje distinto de 0, por ejemplo 5 para subir o -5 para bajar.");
        }

        var usuarioId = sesion.UsuarioId!.Value;
        var productos = (await catalogo.ProductosAsync(cancelacion))
            .Where(p => p.TienePrecio && (categoriaId is null || p.CategoriaId == categoriaId))
            .ToList();

        foreach (var producto in productos)
        {
            var nuevo = AjustadorPrecios.AjustarPrecioNormal(producto.PrecioNormal, porcentajeConSigno);
            if (nuevo.EsFalla)
            {
                return Resultado<int>.DesdeFalla(nuevo);
            }

            var cambio = producto.CambiarPrecio(nuevo.Valor, usuarioId, reloj.AhoraUtc);
            if (cambio.EsFalla)
            {
                return Resultado<int>.DesdeFalla(cambio);
            }

            catalogo.AgregarHistorial(cambio.Valor);
        }

        var alcance = categoriaId is null ? "todos los productos" : $"la categoría {(await catalogo.CategoriaAsync(categoriaId.Value, cancelacion))?.Nombre}";
        bitacora.Registrar(AccionBitacora.CambioPrecio, $"Ajuste de {porcentajeConSigno:+0.##;-0.##} % al precio normal de {alcance} ({productos.Count} productos)");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(productos.Count);
    }

    // ============ Plantilla (D-21) ============

    /// <summary>Se ofrece al Dueño en su primer ingreso, solo si el catálogo está vacío.</summary>
    public async Task<bool> OfrecerPlantillaAsync(CancellationToken cancelacion = default) =>
        EsDueno() && await plantilla.CatalogoVacioAsync(cancelacion);

    public async Task<Resultado> AplicarPlantillaAsync(CancellationToken cancelacion = default) =>
        EsDueno()
            ? await plantilla.AplicarAsync(cancelacion)
            : Resultado.Falla("permiso.denegado", "Solo el dueño puede cargar la plantilla del catálogo.");

    // ============ Apoyo ============

    // Sección 7: catálogo, categorías, tipos de cliente y precios: el Cajero solo consulta.
    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.EditarCatalogoYPrecios) == Acceso.Permitido;

    private static bool NombreRepetido(IEnumerable<(int Id, string Nombre)> existentes, string nombre, int? excepto) =>
        existentes.Any(e => e.Id != excepto && string.Equals(e.Nombre, nombre.Trim(), StringComparison.CurrentCultureIgnoreCase));

    private static string Describir(TipoCliente tipo) =>
        tipo.ModoPrecio == ModoPrecio.Porcentaje ? $"{tipo.Nombre} ({tipo.Porcentaje} menos)" : $"{tipo.Nombre} (lista propia)";
}
