using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

public sealed class Categoria : Entidad
{
    private Categoria()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public int Orden { get; private set; }

    public static Resultado<Categoria> Crear(string nombre, int orden)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla<Categoria>("categoria.sin-nombre", "Escribe el nombre de la categoría.");
        }

        return Resultado.Exito(new Categoria { Nombre = nombre.Trim(), Orden = orden });
    }

    public Resultado Renombrar(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla("categoria.sin-nombre", "Escribe el nombre de la categoría.");
        }

        Nombre = nombre.Trim();
        return Resultado.Exito();
    }

    public void CambiarOrden(int orden) => Orden = orden;
}

/// <summary>Producto que se vende por kilo o por pieza (antes "Corte"). Sin existencias: RN-13.</summary>
public sealed class Producto : Entidad
{
    private Producto()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    // RN-21: exactamente una categoría.
    public int CategoriaId { get; private set; }

    public UnidadVenta Unidad { get; private set; }

    public Dinero PrecioNormal { get; private set; }

    public bool Favorito { get; private set; }

    public bool Activo { get; private set; }

    /// <summary>D-100: solo productos por pieza; la carne y lo demás a granel se capturan a mano.</summary>
    public string? CodigoBarras { get; private set; }

    public static Resultado<Producto> Crear(string nombre, int categoriaId, UnidadVenta unidad, Dinero precioNormal, bool favorito = false)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla<Producto>("producto.sin-nombre", "Escribe el nombre del producto.");
        }

        if (!precioNormal.EsPositivo)
        {
            return Resultado.Falla<Producto>("producto.precio", "El precio debe ser mayor que $0.00.");
        }

        return Resultado.Exito(new Producto
        {
            Nombre = nombre.Trim(),
            CategoriaId = categoriaId,
            Unidad = unidad,
            PrecioNormal = precioNormal,
            Favorito = favorito,
            Activo = true,
        });
    }

    /// <summary>
    /// Producto de la plantilla de catálogo (D-21): sin precio y desactivado. No se puede
    /// vender hasta que el Dueño le ponga precio y lo active.
    /// </summary>
    public static Resultado<Producto> CrearSinPrecio(string nombre, int categoriaId, UnidadVenta unidad)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla<Producto>("producto.sin-nombre", "Escribe el nombre del producto.");
        }

        return Resultado.Exito(new Producto
        {
            Nombre = nombre.Trim(),
            CategoriaId = categoriaId,
            Unidad = unidad,
            PrecioNormal = Dinero.Cero,
            Activo = false,
        });
    }

    public bool TienePrecio => PrecioNormal.EsPositivo;

    /// <summary>Cambia el precio normal y devuelve el registro para el historial (RF-07).</summary>
    public Resultado<HistorialPrecio> CambiarPrecio(Dinero nuevoPrecio, int usuarioId, DateTime ahoraUtc)
    {
        if (!nuevoPrecio.EsPositivo)
        {
            return Resultado.Falla<HistorialPrecio>("producto.precio", "El precio debe ser mayor que $0.00.");
        }

        var historial = new HistorialPrecio(this, PrecioNormal, nuevoPrecio, usuarioId, ahoraUtc);
        PrecioNormal = nuevoPrecio;
        return Resultado.Exito(historial);
    }

    /// <summary>
    /// Registro del alta para el historial (prototipo 11c: "El alta queda en el historial de precios").
    /// Un alta es un cambio desde $0.00.
    /// </summary>
    public HistorialPrecio RegistrarAlta(int usuarioId, DateTime ahoraUtc) =>
        new(this, Dinero.Cero, PrecioNormal, usuarioId, ahoraUtc);

    public Resultado Renombrar(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla("producto.sin-nombre", "Escribe el nombre del producto.");
        }

        Nombre = nombre.Trim();
        return Resultado.Exito();
    }

    public Resultado CambiarUnidad(UnidadVenta unidad)
    {
        if (unidad != UnidadVenta.Pieza && CodigoBarras is not null)
        {
            return Resultado.Falla(
                "producto.codigo-barras-kilo",
                $"{Nombre} tiene código de barras y solo los productos por pieza lo llevan. Quítale el código antes de venderlo por kilo.");
        }

        Unidad = unidad;
        return Resultado.Exito();
    }

    /// <summary>D-100: asigna, cambia o quita (null) el código de barras. La repetición la revisa el catálogo.</summary>
    public Resultado AsignarCodigoBarras(string? codigo)
    {
        var limpio = ValidadorCodigoBarras.Normalizar(codigo);
        if (limpio is null)
        {
            CodigoBarras = null;
            return Resultado.Exito();
        }

        if (Unidad != UnidadVenta.Pieza)
        {
            return Resultado.Falla(
                "producto.codigo-barras-kilo",
                $"{Nombre} se vende por kilo. El código de barras es solo para productos por pieza; la carne se captura a mano.");
        }

        var valido = ValidadorCodigoBarras.Validar(limpio);
        if (valido.EsFalla)
        {
            return valido;
        }

        CodigoBarras = limpio;
        return Resultado.Exito();
    }

    public void MoverACategoria(int categoriaId) => CategoriaId = categoriaId;

    public void MarcarFavorito(bool favorito) => Favorito = favorito;

    public void Desactivar() => Activo = false;

    public Resultado Activar()
    {
        if (!TienePrecio)
        {
            return Resultado.Falla("producto.activar-sin-precio", $"{Nombre} no tiene precio. Ponle precio antes de activarlo.");
        }

        Activo = true;
        return Resultado.Exito();
    }
}

public sealed class HistorialPrecio : Entidad
{
    private HistorialPrecio()
    {
    }

    internal HistorialPrecio(Producto producto, Dinero anterior, Dinero nuevo, int usuarioId, DateTime fechaUtc)
    {
        Producto = producto;
        Anterior = anterior;
        Nuevo = nuevo;
        UsuarioId = usuarioId;
        FechaUtc = fechaUtc;
    }

    public Producto Producto { get; private set; } = null!;

    public bool EsAlta => Anterior.EsCero;

    public Dinero Anterior { get; private set; }

    public Dinero Nuevo { get; private set; }

    public int UsuarioId { get; private set; }

    public DateTime FechaUtc { get; private set; }
}

public sealed class TipoCliente : Entidad
{
    private TipoCliente()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public ModoPrecio ModoPrecio { get; private set; }

    /// <summary>Descuento sobre el precio normal; solo en modo Porcentaje.</summary>
    public Porcentaje? Porcentaje { get; private set; }

    public static Resultado<TipoCliente> Crear(string nombre, ModoPrecio modo, Porcentaje? porcentaje = null)
    {
        var tipo = new TipoCliente();
        var resultado = tipo.Configurar(nombre, modo, porcentaje);
        return resultado.EsExito ? Resultado.Exito(tipo) : Resultado<TipoCliente>.DesdeFalla(resultado);
    }

    // PENDIENTE-CONFIRMAR (P-04): el cambio aplica a ventas nuevas porque cada renglón guarda su precio.
    public Resultado Configurar(string nombre, ModoPrecio modo, Porcentaje? porcentaje)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla("tipo-cliente.sin-nombre", "Escribe el nombre del tipo de cliente.");
        }

        if (modo == ModoPrecio.Porcentaje && porcentaje is null)
        {
            return Resultado.Falla("tipo-cliente.sin-porcentaje", "Escribe el porcentaje de descuento sobre el precio normal.");
        }

        Nombre = nombre.Trim();
        ModoPrecio = modo;
        Porcentaje = modo == ModoPrecio.Porcentaje ? porcentaje : null;
        return Resultado.Exito();
    }
}

/// <summary>Precio de un producto en la lista propia de un tipo de cliente.</summary>
public sealed class PrecioLista : Entidad
{
    private PrecioLista()
    {
    }

    public PrecioLista(int tipoClienteId, int productoId, Dinero precio)
    {
        TipoClienteId = tipoClienteId;
        ProductoId = productoId;
        Precio = precio;
    }

    public int TipoClienteId { get; private set; }

    public int ProductoId { get; private set; }

    public Dinero Precio { get; private set; }

    public void CambiarPrecio(Dinero precio) => Precio = precio;
}

/// <summary>Precio de un producto para un cliente; gana sobre la lista (RN-01). Solo el Dueño (RN-22).</summary>
public sealed class PrecioEspecial : Entidad
{
    private PrecioEspecial()
    {
    }

    public PrecioEspecial(int clienteId, int productoId, Dinero precio)
    {
        ClienteId = clienteId;
        ProductoId = productoId;
        Precio = precio;
    }

    public int ClienteId { get; private set; }

    public int ProductoId { get; private set; }

    public Dinero Precio { get; private set; }

    public void CambiarPrecio(Dinero precio) => Precio = precio;
}
