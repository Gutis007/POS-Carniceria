using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

public sealed record RenglonCapturaDto(int Indice, int ProductoId, string Producto, Cantidad Cantidad, Dinero PrecioUnitario, Dinero Importe, bool PrecioManual);

/// <summary>RF-15: renglones de la última compra cargados en la venta; <see cref="Omitidos"/> son los que ya no se venden.</summary>
public sealed record CompraRepetidaDto(EstadoVentaDto Estado, Folio Folio, IReadOnlyList<string> Omitidos);

/// <summary>Lo que muestra la pantalla de Ventas. Todas las cifras las calcula el dominio.</summary>
public sealed record EstadoVentaDto(
    bool HayVenta,
    string? Cliente,
    string? TipoCliente,
    IReadOnlyList<RenglonCapturaDto> Renglones,
    Dinero Subtotal,
    Dinero Descuento,
    string? MotivoDescuento,
    Dinero Total,
    bool TieneCliente,
    decimal Kilos,
    int Piezas,
    Folio? PedidoFolio = null,
    DateTime? PedidoEntregaLocal = null,
    int? PedidoId = null);

public sealed record CobroDto(int VentaId, Folio Folio, Dinero Total, FormaPago FormaPago, Dinero Recibido, Dinero Cambio, bool TicketImpreso, string? AvisoImpresion);

/// <summary>Botón de producto en Ventas, con el precio que le toca al cliente de la venta (RN-01).</summary>
/// <summary>Producto para vender; <see cref="Precio"/> es el del cliente de la venta (RN-01). <see cref="Categoria"/>: D-110.</summary>
public sealed record ProductoVentaDto(int Id, string Nombre, int CategoriaId, UnidadVenta Unidad, Dinero Precio, bool Favorito, string Categoria = "");

/// <summary>
/// D-110: resultado de escanear en Ventas. Un producto por pieza se agrega solo (<see cref="Estado"/>); uno por kilo
/// pide la cantidad (<see cref="PideCantidad"/>), que se pesa en la ventana de cantidad.
/// </summary>
public sealed record EscaneoVentaDto(EstadoVentaDto? Estado, ProductoVentaDto? PideCantidad);

/// <summary>D-110: lo que muestra la ventana de cantidad: la cantidad válida, el precio por unidad y el importe estimado (RN-02).</summary>
public sealed record EstimacionRenglonDto(Cantidad Cantidad, Dinero PrecioUnitario, Dinero Importe);

public sealed record CategoriaVentaDto(int Id, string Nombre, int Productos);

public sealed record CatalogoVentaDto(IReadOnlyList<CategoriaVentaDto> Categorias, IReadOnlyList<ProductoVentaDto> Productos);

/// <summary>Opción de F2: un cliente registrado, un tipo de cliente o mostrador (ambos nulos).</summary>
public sealed record OpcionClienteDto(int? ClienteId, int? TipoClienteId, string Nombre, string Detalle);

/// <summary>Ventana 03d Venta a crédito (RF-34, RF-36, RN-09). Todo lo calcula el servicio.</summary>
public sealed record CreditoVentaDto(
    string Cliente,
    string? TipoCliente,
    int PlazoDias,
    Dinero SaldoActual,
    Dinero EstaVenta,
    Dinero SaldoDespues,
    Dinero Limite,
    Dinero DisponibleDespues,
    DateOnly Vencimiento,
    bool RequiereAutorizacion);

/// <summary>Renglón de la lista de tickets del turno (F9, D-55).</summary>
public sealed record TicketTurnoDto(int VentaId, Folio Folio, DateTime HoraLocal, string Cliente, Dinero Total, FormaPago FormaPago, EstadoVenta Estado);

public sealed record BarraEstadoDto(Folio SiguienteFolio, DateTime? CajaAbiertaLocal);

public static class CodigosVenta
{
    /// <summary>El descuento pasa del límite: la pantalla pide el PIN del Dueño (RN-04).</summary>
    public const string DescuentoRequiereAutorizacion = "venta.descuento-requiere-autorizacion";

    /// <summary>La venta a crédito pasa el límite del cliente: la pantalla pide el PIN del Dueño (RF-36).</summary>
    public const string CreditoRequiereAutorizacion = "venta.credito-requiere-autorizacion";

    public const string ImpresoraNoConfigurada = "impresora.no-configurada";

    /// <summary>Cancelar una venta sin cobrar que ya tiene productos: la pantalla pide el PIN del Dueño (D-50).</summary>
    /// <summary>Cambiar el precio de un renglón a mano: la pantalla pide el PIN del Dueño (RF-20).</summary>
    public const string PrecioManualRequiereAutorizacion = "venta.precio-manual-requiere-autorizacion";

    public const string CancelarCapturaRequiereAutorizacion = "venta.cancelar-captura-requiere-autorizacion";

    /// <summary>"−" sobre un renglón con 1 pieza: la pantalla pregunta si se quita el artículo (D-101).</summary>
    public const string QuitarUltimaPieza = "venta.quitar-ultima-pieza";
}
