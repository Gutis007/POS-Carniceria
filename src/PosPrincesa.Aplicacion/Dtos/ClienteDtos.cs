using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

/// <summary>Renglón de la lista de clientes activos (pantalla 05).</summary>
public sealed record ClienteFilaDto(int Id, string Nombre, string TipoCliente, Dinero Saldo);

/// <summary>Pantalla 05: lista y permisos de quien tiene la sesión (sección 7).</summary>
public sealed record ClientesDto(
    IReadOnlyList<ClienteFilaDto> Clientes,
    int DadosDeBaja,
    bool PuedeCambiarCredito,
    bool PuedeDarDeBaja);

/// <summary>Ticket a crédito con saldo (RN-09). Los días de atraso solo cuentan si está vencida.</summary>
public sealed record TicketSaldoDto(Folio Folio, DateOnly FechaVenta, DateOnly Vencimiento, Dinero Saldo, EstadoCuenta Estado, int DiasAtraso);

/// <summary>Precio especial (RN-01, RF-14) con el precio que tendría por su lista, para comparar.</summary>
public sealed record PrecioEspecialDto(int ProductoId, string Producto, UnidadVenta Unidad, Dinero Precio, Dinero PrecioLista);

/// <summary>Cargo (venta a crédito) o abono del cliente. <see cref="Saldo"/> es el saldo después del movimiento.</summary>
public sealed record MovimientoClienteDto(DateTime FechaLocal, string Concepto, string Folio, Dinero? Cargo, Dinero? Abono, Dinero Saldo);

/// <summary>Detalle del cliente marcado en la pantalla 05.</summary>
public sealed record ClienteDetalleDto(
    int Id,
    string Nombre,
    int TipoClienteId,
    string TipoCliente,
    string Lista,
    string? Telefono,
    string? Nota,
    bool Activo,
    Dinero Saldo,
    Dinero SaldoAFavor,
    Dinero LimiteCredito,
    Dinero Disponible,
    int PlazoDias,
    IReadOnlyList<TicketSaldoDto> Tickets,
    IReadOnlyList<PrecioEspecialDto> PreciosEspeciales,
    IReadOnlyList<MovimientoClienteDto> MovimientosRecientes);

/// <summary>Datos del alta o la edición (pantallas 05b y 05c). Límite y plazo solo los toma el Dueño (RN-22).</summary>
public sealed record ClienteEdicion(int? Id, string Nombre, int TipoClienteId, string? Telefono, string? Nota, Dinero LimiteCredito, int PlazoDias);

/// <summary>Tipo de cliente para elegir en el alta o la edición, con la lista que usa.</summary>
public sealed record TipoClienteOpcionDto(int Id, string Nombre, string Lista);

/// <summary>Pantalla 05d: lo que revisa RN-20 antes de dar de baja.</summary>
public sealed record RevisionBajaDto(string Cliente, Dinero Saldo, Dinero SaldoAFavor, int PedidosPendientes, bool SePuede, string? Motivo);

/// <summary>Pantalla 05f: cliente dado de baja.</summary>
public sealed record ClienteBajaDto(int Id, string Nombre, string? Telefono, string TipoCliente, DateTime? FechaBajaLocal, string? PorQuien, string? Motivo);

/// <summary>Producto que se puede elegir en "Agregar precio especial" (pantalla 05g).</summary>
public sealed record ProductoPrecioEspecialDto(int ProductoId, string Producto, UnidadVenta Unidad, Dinero PrecioNormal, Dinero PrecioLista, Dinero? PrecioEspecial);

/// <summary>Cómo se compara el precio especial con el de la lista: diferencia por unidad y porcentaje.</summary>
public sealed record ComparacionPrecioDto(Dinero Diferencia, decimal Porcentaje);

// ============ Abonos (pantalla 06) ============

/// <summary>Cómo se repartiría un abono entre los tickets (RN-18), antes de registrarlo.</summary>
public sealed record RepartoTicketDto(Folio Folio, DateOnly Vencimiento, EstadoCuenta Estado, Dinero Debe, Dinero SeAbona, Dinero Queda);

public sealed record VistaAbonoDto(
    int ClienteId,
    string Cliente,
    string? TipoCliente,
    int PlazoDias,
    Dinero SaldoActual,
    Dinero Abono,
    Dinero NuevoSaldo,
    Dinero SaldoAFavorGenerado,
    IReadOnlyList<RepartoTicketDto> Reparto);

public sealed record AbonoRegistradoDto(Folio Folio, Dinero Monto, Dinero NuevoSaldo, Dinero SaldoAFavorGenerado, IReadOnlyList<string> Tickets);

// ============ Estado de cuenta (pantalla 05e) ============

public sealed record EstadoCuentaDto(
    string NombreNegocio,
    string Cliente,
    string TipoCliente,
    string? Telefono,
    Dinero LimiteCredito,
    int PlazoDias,
    Dinero Disponible,
    DateOnly Desde,
    DateOnly Hasta,
    DateTime EmitidoLocal,
    string EmitidoPor,
    Dinero SaldoAnterior,
    Dinero Cargos,
    Dinero Abonos,
    Dinero SaldoActual,
    IReadOnlyList<MovimientoClienteDto> Movimientos,
    IReadOnlyList<TicketSaldoDto> TicketsPendientes);
