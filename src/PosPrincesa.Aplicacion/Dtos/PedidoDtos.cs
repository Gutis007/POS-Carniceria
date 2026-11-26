using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

/// <summary>Pedido pendiente en Inicio (RF-48), clasificado con RN-08.</summary>
public sealed record PedidoPendienteDto(
    int Id,
    Folio Folio,
    int ClienteId,
    string Cliente,
    DateTime EntregaLocal,
    ClasificacionPedido Clasificacion,
    string Detalle,
    Dinero Total);

/// <summary>Ticket con saldo en Inicio (RF-49), clasificado con RN-09.</summary>
public sealed record CuentaInicioDto(int ClienteId, string Cliente, TicketSaldoDto Ticket);

/// <summary>
/// Renglón del pedido en el editor. <see cref="Id"/> nulo = renglón nuevo (toma el precio de hoy, P-01);
/// con Id conserva el precio con que se capturó (RN-19).
/// </summary>
public sealed record RenglonPedidoDto(int? Id, int ProductoId, string Producto, Cantidad Cantidad, Dinero Precio, Dinero Importe);

/// <summary>Pedido abierto en el editor (pantallas 07 y 07b).</summary>
public sealed record PedidoEdicionDto(
    int? Id,
    Folio Folio,
    int? ClienteId,
    string? Cliente,
    string? Lista,
    DateTime EntregaLocal,
    string? Nota,
    IReadOnlyList<RenglonPedidoDto> Renglones);

/// <summary>Lo que se guarda: el servicio vuelve a poner los precios (RN-19, P-01), no los toma de la pantalla.</summary>
public sealed record PedidoBorrador(int? Id, int ClienteId, DateTime EntregaLocal, string? Nota, IReadOnlyList<RenglonBorrador> Renglones);

public sealed record RenglonBorrador(int? Id, int ProductoId, decimal Cantidad);

/// <summary>Totales del borrador; los calcula el dominio.</summary>
public sealed record ResumenPedidoDto(int Renglones, decimal Kilos, int Piezas, Dinero Total);

/// <summary>Resumen del pedido para la ventana de cancelar (07c) y "Ver pedido" al surtir.</summary>
public sealed record PedidoResumenDto(int Id, Folio Folio, string Cliente, DateTime EntregaLocal, string Detalle, Dinero Total, string? Nota);
