using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Infraestructura.Datos;

public sealed class RepositorioCatalogoEf(PosDbContext contexto) : IRepositorioCatalogo
{
    public async Task<IReadOnlyList<Categoria>> CategoriasAsync(CancellationToken cancelacion = default) =>
        await contexto.Categorias.ToListAsync(cancelacion);

    public Task<Categoria?> CategoriaAsync(int id, CancellationToken cancelacion = default) =>
        contexto.Categorias.SingleOrDefaultAsync(c => c.Id == id, cancelacion);

    public void AgregarCategoria(Categoria categoria) => contexto.Categorias.Add(categoria);

    public void QuitarCategoria(Categoria categoria) => contexto.Categorias.Remove(categoria);

    public async Task<IReadOnlyList<Producto>> ProductosAsync(CancellationToken cancelacion = default) =>
        await contexto.Productos.ToListAsync(cancelacion);

    public Task<Producto?> ProductoAsync(int id, CancellationToken cancelacion = default) =>
        contexto.Productos.SingleOrDefaultAsync(p => p.Id == id, cancelacion);

    public void AgregarProducto(Producto producto) => contexto.Productos.Add(producto);

    public void AgregarHistorial(HistorialPrecio historial) => contexto.HistorialPrecios.Add(historial);

    public async Task<IReadOnlyList<RegistroHistorial>> HistorialAsync(int productoId, CancellationToken cancelacion = default)
    {
        var filas = await (
            from h in contexto.HistorialPrecios
            join u in contexto.Usuarios on h.UsuarioId equals u.Id
            where EF.Property<int>(h, "ProductoId") == productoId
            select new { Historial = h, u.Nombre })
            .ToListAsync(cancelacion);

        // SQLite no ordena bien DateTime convertido; se ordena en memoria (pocos registros por producto).
        return filas
            .OrderByDescending(f => f.Historial.FechaUtc)
            .ThenByDescending(f => f.Historial.Id)
            .Select(f => new RegistroHistorial(f.Historial, f.Nombre))
            .ToList();
    }

    public async Task<IReadOnlyList<TipoCliente>> TiposClienteAsync(CancellationToken cancelacion = default) =>
        await contexto.TiposCliente.ToListAsync(cancelacion);

    public Task<TipoCliente?> TipoClienteAsync(int id, CancellationToken cancelacion = default) =>
        contexto.TiposCliente.SingleOrDefaultAsync(t => t.Id == id, cancelacion);

    public void AgregarTipoCliente(TipoCliente tipo) => contexto.TiposCliente.Add(tipo);

    public async Task<IReadOnlyList<PrecioLista>> PreciosListaAsync(CancellationToken cancelacion = default) =>
        await contexto.PreciosLista.ToListAsync(cancelacion);

    public void AgregarPrecioLista(PrecioLista precio) => contexto.PreciosLista.Add(precio);

    public void QuitarPrecioLista(PrecioLista precio) => contexto.PreciosLista.Remove(precio);

    public async Task<IReadOnlyDictionary<int, int>> ClientesPorTipoAsync(CancellationToken cancelacion = default) =>
        await contexto.Clientes
            .Where(c => c.Activo)
            .GroupBy(c => c.TipoClienteId)
            .Select(g => new { g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Cantidad, cancelacion);
}
