using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

public sealed class CatalogoTests : IDisposable
{
    private readonly Entorno _entorno = new();

    public CatalogoTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.FijarPinInicial(ProtectorPin.Proteger("1234"));
        contexto.Usuarios.Add(Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor);
        contexto.SaveChanges();
        DuenoId = dueno.Id;
        AnaId = contexto.Usuarios.Single(u => u.Nombre == "Ana").Id;
        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Dueño");
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private async Task<int> CategoriaAsync(string nombre)
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Catalogo.CrearCategoriaAsync(nombre)).EsExito);
        return (await op.Contexto.Categorias.SingleAsync(c => c.Nombre == nombre)).Id;
    }

    private async Task<int> TipoAsync(string nombre)
    {
        using var contexto = _entorno.NuevoContexto();
        return (await contexto.TiposCliente.SingleAsync(t => t.Nombre == nombre)).Id;
    }

    private async Task<int> ProductoAsync(int categoriaId, string nombre, decimal precio, IReadOnlyDictionary<int, Dinero?>? listas = null)
    {
        using var op = _entorno.NuevaOperacion();
        var id = await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(null, nombre, categoriaId, UnidadVenta.Kilo, P(precio), Favorito: true, Activo: true, listas ?? new Dictionary<int, Dinero?>()));
        Assert.True(id.EsExito, id.MensajeError);
        return id.Valor;
    }

    private async Task<CatalogoDto> CatalogoAsync()
    {
        using var op = _entorno.NuevaOperacion();
        return await op.Catalogo.ObtenerAsync();
    }

    [Fact]
    public async Task RF05_AltaDeProducto_QuedaEnElHistorialYEnLaBitacora()
    {
        var res = await CategoriaAsync("Res");
        var bistec = await ProductoAsync(res, "Bistec", 175m);

        using var op = _entorno.NuevaOperacion();
        var historial = await op.Catalogo.HistorialAsync(bistec);
        var alta = Assert.Single(historial);
        Assert.True(alta.EsAlta);
        Assert.Equal(P(175m), alta.Nuevo);
        Assert.Equal("Dueño", alta.Usuario);
        Assert.Contains(await op.Contexto.Bitacora.ToListAsync(), b => b.Detalle == "Alta de Bistec: $175.00");
    }

    [Fact]
    public async Task RF07_CambioDePrecio_QuedaEnElHistorial_DelMasRecienteAlMasAntiguo()
    {
        var res = await CategoriaAsync("Res");
        var bistec = await ProductoAsync(res, "Bistec", 175m);

        foreach (var precio in new[] { 180m, 185m })
        {
            _entorno.Reloj.AhoraUtc = _entorno.Reloj.AhoraUtc.AddDays(1);
            using var op = _entorno.NuevaOperacion();
            var guardado = await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(bistec, "Bistec", res, UnidadVenta.Kilo, P(precio), true, true, new Dictionary<int, Dinero?>()));
            Assert.True(guardado.EsExito);
        }

        using var leer = _entorno.NuevaOperacion();
        var historial = await leer.Catalogo.HistorialAsync(bistec);
        Assert.Equal([(P(180m), P(185m)), (P(175m), P(180m)), (Dinero.Cero, P(175m))], historial.Select(h => (h.Anterior, h.Nuevo)));
    }

    [Fact]
    public async Task RN01_PreciosPorTipo_ListaPropiaYPorcentaje()
    {
        var res = await CategoriaAsync("Res");
        var taqueria = await TipoAsync("Taquería");
        var fondita = await TipoAsync("Fondita");
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Catalogo.GuardarTipoClienteAsync(fondita, "Fondita", ModoPrecio.Porcentaje, Porcentaje.De(5m));
        }

        await ProductoAsync(res, "Bistec", 185m, new Dictionary<int, Dinero?> { [taqueria] = P(175m) });

        var bistec = Assert.Single((await CatalogoAsync()).Productos);
        Assert.Equal(P(175m), bistec.PrecioPorTipo[taqueria]);
        Assert.Equal(P(175.75m), bistec.PrecioPorTipo[fondita]);
        Assert.Equal(P(185m), bistec.PrecioPorTipo[await TipoAsync("Mostrador")]);
    }

    [Fact]
    public async Task RN21_CategoriaConProductos_NoSeElimina_YVaciaSi()
    {
        var res = await CategoriaAsync("Res");
        var pollo = await CategoriaAsync("Pollo");
        await ProductoAsync(res, "Bistec", 185m);

        using var op = _entorno.NuevaOperacion();
        var conProductos = await op.Catalogo.EliminarCategoriaAsync(res);
        Assert.True(conProductos.EsFalla);
        Assert.Contains("tiene 1 producto", conProductos.MensajeError);
        Assert.True((await op.Catalogo.EliminarCategoriaAsync(pollo)).EsExito);
    }

    [Fact]
    public async Task RF06_CategoriasSeOrdenanComoLasPoneElDueno()
    {
        await CategoriaAsync("Res");
        var cerdo = await CategoriaAsync("Cerdo");
        await CategoriaAsync("Pollo");

        using (var op = _entorno.NuevaOperacion())
        {
            await op.Catalogo.MoverCategoriaAsync(cerdo, -1);
        }

        Assert.Equal(["Cerdo", "Res", "Pollo"], (await CatalogoAsync()).Categorias.Select(c => c.Nombre));
    }

    [Fact]
    public async Task P03_AjustePorPorcentaje_SoloCambiaPrecioNormal_YDejaHistorial()
    {
        var res = await CategoriaAsync("Res");
        var cerdo = await CategoriaAsync("Cerdo");
        var taqueria = await TipoAsync("Taquería");
        var bistec = await ProductoAsync(res, "Bistec", 185m, new Dictionary<int, Dinero?> { [taqueria] = P(175m) });
        await ProductoAsync(cerdo, "Chamorro", 170m);

        using (var op = _entorno.NuevaOperacion())
        {
            var ajuste = await op.Catalogo.AjustarPreciosAsync(10m, res);
            Assert.Equal(1, ajuste.Valor);
        }

        var catalogo = await CatalogoAsync();
        var producto = catalogo.Productos.Single(p => p.Id == bistec);
        Assert.Equal(P(203.50m), producto.PrecioNormal);
        Assert.Equal(P(175m), producto.PrecioPorTipo[taqueria]); // La lista propia no cambia.
        Assert.Equal(P(170m), catalogo.Productos.Single(p => p.Nombre == "Chamorro").PrecioNormal); // Otra categoría.

        using var leer = _entorno.NuevaOperacion();
        Assert.Equal(2, (await leer.Catalogo.HistorialAsync(bistec)).Count);
    }

    [Fact]
    public async Task D100_CodigoDeBarras_CualquieraLoAsigna_SoloPorPieza_SinRepetir_YVaALaBitacora()
    {
        int salchicha, chorizo, bistec;
        var sinListas = new Dictionary<int, Dinero?>();
        var res = await CategoriaAsync("Salchichonería");
        using (var op = _entorno.NuevaOperacion())
        {
            salchicha = (await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(null, "Salchicha pavo 500 g", res, UnidadVenta.Pieza, Dinero.Pesos(45m), false, true, sinListas, "7501234567890"))).Valor;
            chorizo = (await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(null, "Chorizo 250 g", res, UnidadVenta.Pieza, Dinero.Pesos(38m), false, true, sinListas))).Valor;
            bistec = (await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(null, "Bistec de prueba", res, UnidadVenta.Kilo, Dinero.Pesos(185m), false, true, sinListas))).Valor;
        }

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal(salchicha, await op.Catalogo.BuscarPorCodigoAsync("7501234567890"));
            Assert.Null(await op.Catalogo.BuscarPorCodigoAsync("999999"));

            Assert.Equal("producto.codigo-repetido", (await op.Catalogo.AsignarCodigoBarrasAsync(chorizo, "7501234567890")).Errores[0].Codigo);
            Assert.Equal("producto.codigo-barras-kilo", (await op.Catalogo.AsignarCodigoBarrasAsync(bistec, "7509999999999")).Errores[0].Codigo);
            Assert.Equal("producto.codigo-barras", (await op.Catalogo.AsignarCodigoBarrasAsync(chorizo, "75 01")).Errores[0].Codigo);
            Assert.True((await op.Catalogo.AsignarCodigoBarrasAsync(chorizo, "7502222222222")).EsExito); // El Cajero sí puede (D-100).
        }

        using var leer = _entorno.NuevaOperacion();
        var registros = await leer.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.CodigoBarras).OrderBy(b => b.Id).ToListAsync();
        Assert.Equal(2, registros.Count);
        Assert.Equal("Chorizo 250 g: sin código → 7502222222222", registros[1].Detalle);
        Assert.Equal(AnaId, registros[1].UsuarioId);
        var productos = (await leer.Catalogo.ObtenerAsync()).Productos;
        Assert.Equal("7502222222222", productos.Single(p => p.Id == chorizo).CodigoBarras);
    }

    [Fact]
    public async Task Seccion7_ElCajeroSoloConsultaElCatalogo()
    {
        var res = await CategoriaAsync("Res");
        var bistec = await ProductoAsync(res, "Bistec", 185m);
        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");

        using var op = _entorno.NuevaOperacion();
        var catalogo = await op.Catalogo.ObtenerAsync();
        Assert.False(catalogo.PuedeEditar);
        Assert.Single(catalogo.Productos);

        Assert.True((await op.Catalogo.CrearCategoriaAsync("Pollo")).EsFalla);
        Assert.True((await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(bistec, "Bistec", res, UnidadVenta.Kilo, P(1m), true, true, new Dictionary<int, Dinero?>()))).EsFalla);
        Assert.True((await op.Catalogo.AjustarPreciosAsync(10m, null)).EsFalla);
        Assert.True((await op.Catalogo.GuardarTipoClienteAsync(null, "Mayoreo", ModoPrecio.ListaPropia, null)).EsFalla);
        Assert.True((await op.Catalogo.EliminarCategoriaAsync(res)).EsFalla);
    }

    [Fact]
    public async Task D21_ProductoSinPrecio_NoSeActiva()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Catalogo.AplicarPlantillaAsync();
        }

        var cecina = (await CatalogoAsync()).Productos.Single(p => p.Nombre == "Cecina");

        using (var op = _entorno.NuevaOperacion())
        {
            var sinPrecio = await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(cecina.Id, "Cecina", cecina.CategoriaId, UnidadVenta.Kilo, Dinero.Cero, false, true, new Dictionary<int, Dinero?>()));
            Assert.True(sinPrecio.EsFalla);

            var conPrecio = await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(cecina.Id, "Cecina", cecina.CategoriaId, UnidadVenta.Kilo, P(240m), false, true, new Dictionary<int, Dinero?>()));
            Assert.True(conPrecio.EsExito, conPrecio.MensajeError);
        }

        using var leer = _entorno.NuevaOperacion();
        Assert.True(Assert.Single(await leer.Catalogo.HistorialAsync(cecina.Id)).EsAlta); // De $0.00 a $240.00.
    }

    [Fact]
    public async Task Q09_NombresRepetidos_SeRechazan()
    {
        var res = await CategoriaAsync("Res");
        await ProductoAsync(res, "Bistec", 185m);

        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Catalogo.GuardarProductoAsync(new ProductoEdicion(null, "bistec", res, UnidadVenta.Kilo, P(1m), false, true, new Dictionary<int, Dinero?>()))).EsFalla);
        Assert.True((await op.Catalogo.CrearCategoriaAsync("RES")).EsFalla);
    }

    [Fact]
    public async Task P04_CambiarTipoDeCliente_NoAlteraVentasEnCaptura()
    {
        var res = await CategoriaAsync("Res");
        await ProductoAsync(res, "Bistec", 185m);
        var fondita = await TipoAsync("Fondita");

        using (var op = _entorno.NuevaOperacion())
        {
            await op.Catalogo.GuardarTipoClienteAsync(fondita, "Fondita", ModoPrecio.Porcentaje, Porcentaje.De(5m));
        }

        var antes = (await CatalogoAsync()).Productos.Single().PrecioPorTipo[fondita];
        var venta = Venta.Iniciar(1, DuenoId, null, fondita, _entorno.Reloj.AhoraUtc);
        venta.AgregarRenglon(1, "Bistec", Cantidad.Crear(1m, UnidadVenta.Kilo, 100m).Valor, antes);

        using (var op = _entorno.NuevaOperacion())
        {
            await op.Catalogo.GuardarTipoClienteAsync(fondita, "Fondita", ModoPrecio.Porcentaje, Porcentaje.De(10m));
        }

        Assert.Equal(P(175.75m), venta.Renglones[0].PrecioUnitario);
        Assert.Equal(P(166.50m), (await CatalogoAsync()).Productos.Single().PrecioPorTipo[fondita]);
    }

    [Fact]
    public async Task D40_CambiarUnidadConPedidosPendientes_SePermiteYElPedidoConservaSuUnidad()
    {
        var res = await CategoriaAsync("Res");
        var bistec = await ProductoAsync(res, "Bistec", 180m);
        int pedidoId;
        await using (var contexto = _entorno.NuevoContexto())
        {
            var cliente = Cliente.Crear("Taquería Don Beto", (await contexto.TiposCliente.FirstAsync()).Id).Valor;
            contexto.Clientes.Add(cliente);
            await contexto.SaveChangesAsync();
            var ahora = _entorno.Reloj.AhoraUtc;
            var pedido = Pedido.Crear(new Folio(SerieFolio.Pedido, 1), cliente.Id, ahora.AddDays(1), null, DuenoId, ahora);
            pedido.AgregarRenglon(bistec, "Bistec", Cantidad.Crear(1.5m, UnidadVenta.Kilo, 100m).Valor, P(180m));
            contexto.Pedidos.Add(pedido);
            await contexto.SaveChangesAsync();
            pedidoId = pedido.Id;
        }

        using (var op = _entorno.NuevaOperacion())
        {
            var guardado = await op.Catalogo.GuardarProductoAsync(
                new ProductoEdicion(bistec, "Bistec", res, UnidadVenta.Pieza, P(180m), true, true, new Dictionary<int, Dinero?>()));
            Assert.True(guardado.EsExito, guardado.MensajeError);
        }

        using var leer = _entorno.NuevoContexto();
        Assert.Equal(UnidadVenta.Pieza, (await leer.Productos.SingleAsync(p => p.Id == bistec)).Unidad);
        var renglon = (await leer.Pedidos.Include(p => p.Renglones).SingleAsync(p => p.Id == pedidoId)).Renglones.Single();
        Assert.Equal(UnidadVenta.Kilo, renglon.Cantidad.Unidad);
        Assert.Equal(1.5m, renglon.Cantidad.Valor);
    }
}
