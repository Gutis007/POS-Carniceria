using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Datos;

public sealed class RepositorioVentasEf(PosDbContext contexto) : IRepositorioVentas
{
    public void Agregar(Venta venta) => contexto.Ventas.Add(venta);

    public Task<Venta?> ObtenerAsync(int id, CancellationToken cancelacion = default) =>
        contexto.Ventas.Include(v => v.Renglones).SingleOrDefaultAsync(v => v.Id == id, cancelacion);

    public async Task<IReadOnlyList<Venta>> DelTurnoAsync(int turnoId, CancellationToken cancelacion = default) =>
        (await contexto.Ventas.Include(v => v.Renglones)
            .Where(v => v.TurnoId == turnoId && v.Estado != EstadoVenta.EnCaptura)
            .ToListAsync(cancelacion))
        .OrderByDescending(v => v.Folio!.Value.Numero)
        .ToList();

    public async Task<Venta?> UltimaCobradaDelClienteAsync(int clienteId, CancellationToken cancelacion = default) =>
        (await contexto.Ventas.Include(v => v.Renglones)
            .Where(v => v.ClienteId == clienteId && v.Estado == EstadoVenta.Cobrada)
            .ToListAsync(cancelacion))
        .OrderByDescending(v => v.CobradaUtc)
        .FirstOrDefault();

    public void AgregarCuenta(CuentaPorCobrar cuenta) => contexto.CuentasPorCobrar.Add(cuenta);

    public async Task<Dinero> SaldoClienteAsync(int clienteId, CancellationToken cancelacion = default)
    {
        var saldos = await contexto.CuentasPorCobrar.Where(c => c.ClienteId == clienteId).Select(c => c.Saldo).ToListAsync(cancelacion);
        return Dinero.Suma(saldos);
    }
}

public sealed class RepositorioClientesEf(PosDbContext contexto) : IRepositorioClientes
{
    public Task<Cliente?> ObtenerAsync(int id, CancellationToken cancelacion = default) =>
        contexto.Clientes.SingleOrDefaultAsync(c => c.Id == id, cancelacion);

    public async Task<Dinero?> PrecioEspecialAsync(int clienteId, int productoId, CancellationToken cancelacion = default) =>
        (await contexto.PreciosEspeciales.SingleOrDefaultAsync(p => p.ClienteId == clienteId && p.ProductoId == productoId, cancelacion))?.Precio;

    public async Task<IReadOnlyList<Cliente>> ListarActivosAsync(CancellationToken cancelacion = default) =>
        await contexto.Clientes.Where(c => c.Activo).OrderBy(c => c.Nombre).ToListAsync(cancelacion);

    public async Task<IReadOnlyDictionary<int, Dinero>> PreciosEspecialesAsync(int clienteId, CancellationToken cancelacion = default) =>
        await contexto.PreciosEspeciales.Where(p => p.ClienteId == clienteId).ToDictionaryAsync(p => p.ProductoId, p => p.Precio, cancelacion);

    public async Task<IReadOnlyList<Cliente>> ListarTodosAsync(CancellationToken cancelacion = default) =>
        await contexto.Clientes.OrderBy(c => c.Nombre).ToListAsync(cancelacion);

    public void Agregar(Cliente cliente) => contexto.Clientes.Add(cliente);

    public async Task<IReadOnlyList<PrecioEspecial>> PreciosEspecialesDeAsync(int clienteId, CancellationToken cancelacion = default) =>
        await contexto.PreciosEspeciales.Where(p => p.ClienteId == clienteId).ToListAsync(cancelacion);

    public Task<PrecioEspecial?> ObtenerPrecioEspecialAsync(int clienteId, int productoId, CancellationToken cancelacion = default) =>
        contexto.PreciosEspeciales.SingleOrDefaultAsync(p => p.ClienteId == clienteId && p.ProductoId == productoId, cancelacion);

    public void AgregarPrecioEspecial(PrecioEspecial precio) => contexto.PreciosEspeciales.Add(precio);

    public void QuitarPrecioEspecial(PrecioEspecial precio) => contexto.PreciosEspeciales.Remove(precio);

    public Task<int> PedidosPendientesAsync(int clienteId, CancellationToken cancelacion = default) =>
        contexto.Pedidos.CountAsync(p => p.ClienteId == clienteId && p.Estado == EstadoPedido.Pendiente, cancelacion);
}

public sealed class RepositorioCuentasEf(PosDbContext contexto) : IRepositorioCuentas
{
    public async Task<IReadOnlyList<CuentaPorCobrar>> DelClienteAsync(int clienteId, CancellationToken cancelacion = default) =>
        await contexto.CuentasPorCobrar.Where(c => c.ClienteId == clienteId).ToListAsync(cancelacion);

    public async Task<IReadOnlyDictionary<int, Dinero>> SaldosPorClienteAsync(CancellationToken cancelacion = default)
    {
        // El dinero se guarda en centavos: se suma en memoria con Dinero, sin aritmética de SQLite.
        var saldos = await contexto.CuentasPorCobrar.Select(c => new { c.ClienteId, c.Saldo }).ToListAsync(cancelacion);
        return saldos.GroupBy(s => s.ClienteId).ToDictionary(g => g.Key, g => Dinero.Suma(g.Select(s => s.Saldo)));
    }

    public async Task<IReadOnlyList<Abono>> AbonosDelClienteAsync(int clienteId, CancellationToken cancelacion = default) =>
        await contexto.Abonos.Include(a => a.Aplicaciones).ThenInclude(a => a.Cuenta)
            .Where(a => a.ClienteId == clienteId).ToListAsync(cancelacion);

    public void AgregarAbono(Abono abono) => contexto.Abonos.Add(abono);

    public async Task<IReadOnlyList<CuentaPorCobrar>> ConSaldoAsync(CancellationToken cancelacion = default) =>
        await contexto.CuentasPorCobrar.Where(c => c.Saldo != Dinero.Cero).ToListAsync(cancelacion);
}

public sealed class RepositorioGastosEf(PosDbContext contexto) : IRepositorioGastos
{
    public async Task<IReadOnlyList<CategoriaGasto>> CategoriasActivasAsync(CancellationToken cancelacion = default) =>
        await contexto.CategoriasGasto.Where(c => c.Activa).OrderBy(c => c.Id).ToListAsync(cancelacion);

    public Task<CategoriaGasto?> CategoriaAsync(int id, CancellationToken cancelacion = default) =>
        contexto.CategoriasGasto.SingleOrDefaultAsync(c => c.Id == id, cancelacion);

    public async Task<IReadOnlyList<CategoriaGasto>> TodasLasCategoriasAsync(CancellationToken cancelacion = default) =>
        await contexto.CategoriasGasto.OrderBy(c => c.Id).ToListAsync(cancelacion);

    public void AgregarCategoria(CategoriaGasto categoria) => contexto.CategoriasGasto.Add(categoria);

    public void Agregar(Gasto gasto) => contexto.Gastos.Add(gasto);

    public async Task<IReadOnlyList<Gasto>> EntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        await contexto.Gastos.Where(g => g.FechaUtc >= desdeUtc && g.FechaUtc < hastaUtc).OrderBy(g => g.FechaUtc).ToListAsync(cancelacion);

    public async Task<IReadOnlyList<GastoRecurrente>> RecurrentesActivosAsync(CancellationToken cancelacion = default) =>
        await contexto.GastosRecurrentes.Where(g => g.Activo).ToListAsync(cancelacion);

    public Task<GastoRecurrente?> RecurrenteAsync(int id, CancellationToken cancelacion = default) =>
        contexto.GastosRecurrentes.SingleOrDefaultAsync(g => g.Id == id, cancelacion);

    public void AgregarRecurrente(GastoRecurrente recurrente) => contexto.GastosRecurrentes.Add(recurrente);

    public async Task<IReadOnlyList<MovimientoEfectivo>> MovimientosEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        await contexto.MovimientosEfectivo.Where(m => m.FechaUtc >= desdeUtc && m.FechaUtc < hastaUtc).OrderBy(m => m.FechaUtc).ToListAsync(cancelacion);

    public void AgregarMovimiento(MovimientoEfectivo movimiento) => contexto.MovimientosEfectivo.Add(movimiento);
}

public sealed class RepositorioPedidosEf(PosDbContext contexto) : IRepositorioPedidos
{
    public void Agregar(Pedido pedido) => contexto.Pedidos.Add(pedido);

    public Task<Pedido?> ObtenerAsync(int id, CancellationToken cancelacion = default) =>
        contexto.Pedidos.Include(p => p.Renglones).SingleOrDefaultAsync(p => p.Id == id, cancelacion);

    public async Task<IReadOnlyList<Pedido>> PendientesAsync(CancellationToken cancelacion = default) =>
        await contexto.Pedidos.Include(p => p.Renglones)
            .Where(p => p.Estado == EstadoPedido.Pendiente)
            .OrderBy(p => p.EntregaUtc)
            .ToListAsync(cancelacion);

    public Task<Pedido?> UltimoDelClienteAsync(int clienteId, CancellationToken cancelacion = default) =>
        contexto.Pedidos.Include(p => p.Renglones)
            .Where(p => p.ClienteId == clienteId && p.Estado != EstadoPedido.Cancelado)
            .OrderByDescending(p => p.CreadoUtc)
            .FirstOrDefaultAsync(cancelacion);
}
