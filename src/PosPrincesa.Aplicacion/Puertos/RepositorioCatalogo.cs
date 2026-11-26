using PosPrincesa.Dominio.Entidades;

namespace PosPrincesa.Aplicacion.Puertos;

public sealed record RegistroHistorial(HistorialPrecio Historial, string NombreUsuario);

public interface IRepositorioCatalogo
{
    Task<IReadOnlyList<Categoria>> CategoriasAsync(CancellationToken cancelacion = default);

    Task<Categoria?> CategoriaAsync(int id, CancellationToken cancelacion = default);

    void AgregarCategoria(Categoria categoria);

    void QuitarCategoria(Categoria categoria);

    Task<IReadOnlyList<Producto>> ProductosAsync(CancellationToken cancelacion = default);

    Task<Producto?> ProductoAsync(int id, CancellationToken cancelacion = default);

    void AgregarProducto(Producto producto);

    void AgregarHistorial(HistorialPrecio historial);

    /// <summary>Del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<RegistroHistorial>> HistorialAsync(int productoId, CancellationToken cancelacion = default);

    Task<IReadOnlyList<TipoCliente>> TiposClienteAsync(CancellationToken cancelacion = default);

    Task<TipoCliente?> TipoClienteAsync(int id, CancellationToken cancelacion = default);

    void AgregarTipoCliente(TipoCliente tipo);

    Task<IReadOnlyList<PrecioLista>> PreciosListaAsync(CancellationToken cancelacion = default);

    void AgregarPrecioLista(PrecioLista precio);

    void QuitarPrecioLista(PrecioLista precio);

    /// <summary>Clientes activos por tipo de cliente.</summary>
    Task<IReadOnlyDictionary<int, int>> ClientesPorTipoAsync(CancellationToken cancelacion = default);
}
