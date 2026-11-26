using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

public sealed record CategoriaDto(int Id, string Nombre, int Orden, int CantidadProductos);

/// <summary>Tipo de cliente con la descripción de su precio en lenguaje cotidiano.</summary>
public sealed record TipoClienteDto(int Id, string Nombre, ModoPrecio Modo, Porcentaje? Porcentaje, int CantidadClientes)
{
    public string Descripcion => Modo switch
    {
        ModoPrecio.Porcentaje when Porcentaje is { } p => $"{p} menos que el precio normal",
        _ => "Lista de precios propia",
    };

    public string TextoClientes => CantidadClientes == 1 ? "1 cliente" : $"{CantidadClientes} clientes";

    /// <summary>Encabezado corto de la columna en la tabla de precios, por ejemplo "−5 %".</summary>
    public string Columna => Modo == ModoPrecio.Porcentaje && Porcentaje is { } p ? $"−{p}" : "lista propia";
}

/// <summary>
/// Producto con su precio por tipo de cliente ya calculado (RN-01 sin precio especial).
/// <see cref="PrecioLista"/> solo trae los precios capturados en listas propias.
/// </summary>
public sealed record ProductoDto(
    int Id,
    string Nombre,
    int CategoriaId,
    UnidadVenta Unidad,
    Dinero PrecioNormal,
    bool Favorito,
    bool Activo,
    IReadOnlyDictionary<int, Dinero> PrecioPorTipo,
    IReadOnlyDictionary<int, Dinero> PrecioLista,
    string? CodigoBarras = null);

public sealed record CatalogoDto(
    bool PuedeEditar,
    IReadOnlyList<CategoriaDto> Categorias,
    IReadOnlyList<TipoClienteDto> TiposCliente,
    IReadOnlyList<ProductoDto> Productos,
    bool PlantillaUsada);

public sealed record VistaPreviaAjusteDto(string Producto, UnidadVenta Unidad, Dinero Antes, Dinero Despues);

public sealed record HistorialPrecioDto(bool EsAlta, Dinero Anterior, Dinero Nuevo, DateTime FechaLocal, string Usuario);

/// <summary>Datos del editor de producto. <see cref="Id"/> null = producto nuevo.</summary>
public sealed record ProductoEdicion(
    int? Id,
    string Nombre,
    int CategoriaId,
    UnidadVenta Unidad,
    Dinero PrecioNormal,
    bool Favorito,
    bool Activo,
    IReadOnlyDictionary<int, Dinero?> PrecioLista,
    string? CodigoBarras = null);
