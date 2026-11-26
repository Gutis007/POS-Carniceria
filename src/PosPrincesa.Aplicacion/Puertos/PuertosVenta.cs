using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Puertos;

public interface IRepositorioVentas
{
    void Agregar(Venta venta);

    Task<Venta?> ObtenerAsync(int id, CancellationToken cancelacion = default);

    /// <summary>Ventas cobradas o canceladas del turno, la más reciente primero (F9, D-55).</summary>
    Task<IReadOnlyList<Venta>> DelTurnoAsync(int turnoId, CancellationToken cancelacion = default);

    /// <summary>RF-15, D-102: la última venta cobrada del cliente (no cuenta las canceladas), con sus renglones.</summary>
    Task<Venta?> UltimaCobradaDelClienteAsync(int clienteId, CancellationToken cancelacion = default);

    void AgregarCuenta(CuentaPorCobrar cuenta);

    /// <summary>Lo que debe el cliente: suma de saldos de sus tickets a crédito.</summary>
    Task<Dinero> SaldoClienteAsync(int clienteId, CancellationToken cancelacion = default);
}

public interface IRepositorioClientes
{
    Task<Cliente?> ObtenerAsync(int id, CancellationToken cancelacion = default);

    Task<Dinero?> PrecioEspecialAsync(int clienteId, int productoId, CancellationToken cancelacion = default);

    Task<IReadOnlyList<Cliente>> ListarActivosAsync(CancellationToken cancelacion = default);

    Task<IReadOnlyDictionary<int, Dinero>> PreciosEspecialesAsync(int clienteId, CancellationToken cancelacion = default);

    /// <summary>Activos y dados de baja, por nombre.</summary>
    Task<IReadOnlyList<Cliente>> ListarTodosAsync(CancellationToken cancelacion = default);

    void Agregar(Cliente cliente);

    Task<IReadOnlyList<PrecioEspecial>> PreciosEspecialesDeAsync(int clienteId, CancellationToken cancelacion = default);

    Task<PrecioEspecial?> ObtenerPrecioEspecialAsync(int clienteId, int productoId, CancellationToken cancelacion = default);

    void AgregarPrecioEspecial(PrecioEspecial precio);

    void QuitarPrecioEspecial(PrecioEspecial precio);

    /// <summary>RN-20: pedidos pendientes del cliente.</summary>
    Task<int> PedidosPendientesAsync(int clienteId, CancellationToken cancelacion = default);
}

/// <summary>Gastos, gastos recurrentes y movimientos de efectivo (RF-41 a RF-47).</summary>
public interface IRepositorioGastos
{
    Task<IReadOnlyList<CategoriaGasto>> CategoriasActivasAsync(CancellationToken cancelacion = default);

    Task<CategoriaGasto?> CategoriaAsync(int id, CancellationToken cancelacion = default);

    /// <summary>Activas e inactivas, para editarlas (D-75).</summary>
    Task<IReadOnlyList<CategoriaGasto>> TodasLasCategoriasAsync(CancellationToken cancelacion = default);

    void AgregarCategoria(CategoriaGasto categoria);

    void Agregar(Gasto gasto);

    /// <summary>Gastos con fecha entre los dos instantes UTC, del más antiguo al más reciente.</summary>
    Task<IReadOnlyList<Gasto>> EntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    Task<IReadOnlyList<GastoRecurrente>> RecurrentesActivosAsync(CancellationToken cancelacion = default);

    Task<GastoRecurrente?> RecurrenteAsync(int id, CancellationToken cancelacion = default);

    void AgregarRecurrente(GastoRecurrente recurrente);

    Task<IReadOnlyList<MovimientoEfectivo>> MovimientosEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    void AgregarMovimiento(MovimientoEfectivo movimiento);
}

/// <summary>Pedidos (RF-30 a RF-33).</summary>
public interface IRepositorioPedidos
{
    void Agregar(Pedido pedido);

    /// <summary>Con sus renglones.</summary>
    Task<Pedido?> ObtenerAsync(int id, CancellationToken cancelacion = default);

    /// <summary>Pendientes con sus renglones, por fecha de entrega.</summary>
    Task<IReadOnlyList<Pedido>> PendientesAsync(CancellationToken cancelacion = default);

    /// <summary>El pedido más reciente del cliente que no se canceló, con sus renglones.</summary>
    Task<Pedido?> UltimoDelClienteAsync(int clienteId, CancellationToken cancelacion = default);
}

/// <summary>Cuentas por cobrar y abonos (RF-34 a RF-38).</summary>
public interface IRepositorioCuentas
{
    /// <summary>Todos los tickets a crédito del cliente, saldados o no.</summary>
    Task<IReadOnlyList<CuentaPorCobrar>> DelClienteAsync(int clienteId, CancellationToken cancelacion = default);

    /// <summary>Lo que debe cada cliente (solo los que deben algo).</summary>
    Task<IReadOnlyDictionary<int, Dinero>> SaldosPorClienteAsync(CancellationToken cancelacion = default);

    /// <summary>Abonos del cliente con sus aplicaciones y los tickets a los que fueron.</summary>
    Task<IReadOnlyList<Abono>> AbonosDelClienteAsync(int clienteId, CancellationToken cancelacion = default);

    void AgregarAbono(Abono abono);

    /// <summary>Todos los tickets con saldo, de todos los clientes (Inicio, RF-49).</summary>
    Task<IReadOnlyList<CuentaPorCobrar>> ConSaldoAsync(CancellationToken cancelacion = default);
}

/// <summary>
/// Cantidad del producto (RNF-21). En la v1 se escribe con el teclado; después se podrá leer de una
/// báscula sin rehacer la venta (CLAUDE.md, sección 14: la báscula queda fuera de la v1).
/// </summary>
public interface IFuentePeso
{
    /// <summary>Peso leído en kilos, o null si la cantidad se captura a mano.</summary>
    Task<decimal?> LeerKilosAsync(CancellationToken cancelacion = default);
}

public sealed record TicketRenglon(string Producto, Cantidad Cantidad, Dinero PrecioUnitario, Dinero Importe);

public sealed record Ticket(
    string NombreNegocio,
    string? Encabezado,
    string? Pie,
    Folio Folio,
    DateTime FechaLocal,
    string Cajero,
    string? Cliente,
    IReadOnlyList<TicketRenglon> Renglones,
    Dinero Subtotal,
    Dinero Descuento,
    Dinero Total,
    string FormaPago,
    Dinero Recibido,
    Dinero Cambio,
    bool AbrirCajon = false);

/// <summary>
/// Impresión del ticket (RF-28). Impresora térmica USB con ESC/POS (D-71); se implementa en el paso 11.
/// Una falla nunca deshace la venta (P-09).
/// </summary>
public interface IImpresoraTickets
{
    Task<Resultado> ImprimirAsync(Ticket ticket, CancellationToken cancelacion = default);

    /// <summary>Texto libre, renglón por renglón (resumen de un reporte, D-81; prueba de Ajustes).</summary>
    Task<Resultado> ImprimirTextoAsync(IReadOnlyList<string> lineas, CancellationToken cancelacion = default);

    /// <summary>"Buscar impresora": las impresoras instaladas en Windows (D-84).</summary>
    Task<IReadOnlyList<string>> ImpresorasInstaladasAsync(CancellationToken cancelacion = default);
}
