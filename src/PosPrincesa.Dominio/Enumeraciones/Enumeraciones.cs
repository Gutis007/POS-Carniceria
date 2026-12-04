namespace PosPrincesa.Dominio.Enumeraciones;

public enum Rol
{
    Dueno,
    Cajero,
}

public enum UnidadVenta
{
    Kilo,
    Pieza,
}

public enum FormaPago
{
    Efectivo,
    Tarjeta,
    Transferencia,
    Credito,
}

public enum EstadoVenta
{
    EnCaptura,
    Cobrada,
    Cancelada,
}

public enum EstadoPedido
{
    Pendiente,
    Surtido,
    Cancelado,
}

public enum ModoPrecio
{
    ListaPropia,
    Porcentaje,
}

public enum TipoMovimientoEfectivo
{
    RetiroDueno,
    OtroIngreso,
}

public enum TipoDescuento
{
    Porcentaje,
    Monto,
}

// RN-08
public enum ClasificacionPedido
{
    Atrasado,
    Hoy,
    Proximo,
}

// RN-09
public enum EstadoCuenta
{
    AlCorriente,
    PorVencer,
    Vencida,
}

/// <summary>D-67: "Cada semana", "Cada quincena" y "Cada mes" (pantalla 08c, nodo 67:757).</summary>
public enum FrecuenciaGasto
{
    Semanal,
    Quincenal,
    Mensual,
}

public enum SerieFolio
{
    Ticket,
    Pedido,

    /// <summary>D-61: los abonos llevan folio A-0000.</summary>
    Abono,
}

/// <summary>D-115: bloques del ticket de venta, en el orden que elige el Dueño.</summary>
public enum SeccionTicket
{
    Encabezado,
    DatosVenta,
    Productos,
    Totales,
    Pie,
}

/// <summary>D-115: alineación del encabezado y del pie del ticket.</summary>
public enum AlineacionTicket
{
    Centrado,
    Izquierda,
}
