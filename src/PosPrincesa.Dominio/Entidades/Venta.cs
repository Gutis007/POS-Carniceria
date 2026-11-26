using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

/// <summary>Venta: EnCaptura → Cobrada → Cancelada. Una venta cobrada nunca se borra (RN-06).</summary>
public sealed class Venta : Entidad
{
    private readonly List<RenglonVenta> _renglones = [];

    private Venta()
    {
    }

    public Folio? Folio { get; private set; }

    public EstadoVenta Estado { get; private set; }

    public int TurnoId { get; private set; }

    public int UsuarioId { get; private set; }

    public int? ClienteId { get; private set; }

    public int? TipoClienteId { get; private set; }

    public int? PedidoId { get; private set; }

    public DateTime CreadaUtc { get; private set; }

    public DateTime? CobradaUtc { get; private set; }

    public IReadOnlyList<RenglonVenta> Renglones => _renglones;

    public Dinero Descuento { get; private set; }

    public string? MotivoDescuento { get; private set; }

    public int? DescuentoAutorizadoPor { get; private set; }

    public FormaPago? FormaPago { get; private set; }

    public Pago? Pago { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    public int? CanceladaAutorizadaPor { get; private set; }

    public DateTime? CanceladaUtc { get; private set; }

    public Dinero Subtotal => CalculadoraVenta.Subtotal(_renglones.Select(r => r.Importe));

    public Dinero Total => CalculadoraVenta.Total(_renglones.Select(r => r.Importe), Descuento);

    public static Venta Iniciar(int turnoId, int usuarioId, int? clienteId, int? tipoClienteId, DateTime ahoraUtc) => new()
    {
        TurnoId = turnoId,
        UsuarioId = usuarioId,
        ClienteId = clienteId,
        TipoClienteId = tipoClienteId,
        Estado = EstadoVenta.EnCaptura,
        CreadaUtc = ahoraUtc,
    };

    /// <summary>
    /// Cambia el cliente de la venta. No vuelve a calcular precios: si la pantalla quiere
    /// proponer los del nuevo cliente, los recalcula con <see cref="CalculadoraPrecio"/>.
    /// </summary>
    public Resultado CambiarCliente(int? clienteId, int? tipoClienteId)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return NoEditable();
        }

        ClienteId = clienteId;
        TipoClienteId = tipoClienteId;
        return Resultado.Exito();
    }

    /// <param name="precioPorUnidad">Precio de <see cref="CalculadoraPrecio"/> (RN-01). Se guarda en el renglón (P-04).</param>
    public Resultado<RenglonVenta> AgregarRenglon(int productoId, string nombreProducto, Cantidad cantidad, Dinero precioPorUnidad)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return Resultado<RenglonVenta>.DesdeFalla(NoEditable());
        }

        var renglon = new RenglonVenta(productoId, nombreProducto, cantidad, precioPorUnidad, precioManual: false);
        _renglones.Add(renglon);
        return Resultado.Exito(renglon);
    }

    // PENDIENTE-CONFIRMAR (P-02): al surtir se puede ajustar la cantidad; el precio es el del pedido (RN-19).
    public Resultado<RenglonVenta> AgregarRenglonDePedido(RenglonPedido renglonPedido, Cantidad cantidadSurtida)
    {
        if (cantidadSurtida.Unidad != renglonPedido.Cantidad.Unidad)
        {
            throw new ArgumentException("La unidad surtida no coincide con la del pedido.", nameof(cantidadSurtida));
        }

        return AgregarRenglon(renglonPedido.ProductoId, renglonPedido.NombreProducto, cantidadSurtida, renglonPedido.PrecioFijado);
    }

    // RF-23: quitar o corregir un renglón antes de cobrar no pide autorización.
    public Resultado QuitarRenglon(RenglonVenta renglon)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return NoEditable();
        }

        return _renglones.Remove(renglon)
            ? Resultado.Exito()
            : throw new ArgumentException("El renglón no es de esta venta.", nameof(renglon));
    }

    public Resultado CambiarCantidad(RenglonVenta renglon, Cantidad cantidad)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return NoEditable();
        }

        PropioRenglon(renglon).CambiarCantidad(cantidad);
        return Resultado.Exito();
    }

    /// <summary>Precio manual de un renglón: siempre con el PIN del Dueño (sección 7).</summary>
    public Resultado CambiarPrecioManual(RenglonVenta renglon, Dinero nuevoPrecio, int? autorizoId)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return NoEditable();
        }

        if (autorizoId is null)
        {
            return Resultado.Falla("venta.precio-manual-sin-autorizacion", "Cambiar el precio a mano necesita la autorización del Dueño.");
        }

        if (!nuevoPrecio.EsPositivo)
        {
            return Resultado.Falla("venta.precio-manual", "El precio debe ser mayor que $0.00.");
        }

        PropioRenglon(renglon).FijarPrecioManual(nuevoPrecio);
        return Resultado.Exito();
    }

    /// <summary>Aplica un descuento evaluado con <see cref="PoliticaDescuento"/>.</summary>
    // RN-04
    public Resultado AplicarDescuento(EvaluacionDescuento evaluacion, int? autorizoId)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return NoEditable();
        }

        if (evaluacion.RequiereAutorizacion && autorizoId is null)
        {
            return Resultado.Falla("venta.descuento-sin-autorizacion", "Este descuento pasa del límite y necesita la autorización del Dueño.");
        }

        if (evaluacion.Monto > Subtotal)
        {
            return Resultado.Falla("venta.descuento-mayor", $"El descuento de {evaluacion.Monto} es mayor que la venta de {Subtotal}.");
        }

        Descuento = evaluacion.Monto;
        MotivoDescuento = evaluacion.Motivo;
        DescuentoAutorizadoPor = evaluacion.RequiereAutorizacion ? autorizoId : null;
        return Resultado.Exito();
    }

    public Resultado QuitarDescuento()
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return NoEditable();
        }

        Descuento = Dinero.Cero;
        MotivoDescuento = null;
        DescuentoAutorizadoPor = null;
        return Resultado.Exito();
    }

    /// <param name="folio">Folio T-0000 generado en la misma transacción (RN-07).</param>
    /// <param name="recibido">Efectivo que entrega el cliente; solo para pago en efectivo.</param>
    /// <param name="cliente">Cliente de la venta; obligatorio y activo si es a crédito (RN-05).</param>
    public Resultado Cobrar(Folio folio, FormaPago formaPago, Dinero? recibido, Cliente? cliente, DateTime ahoraUtc)
    {
        if (Estado != EstadoVenta.EnCaptura)
        {
            return Resultado.Falla("venta.ya-cobrada", "Esta venta ya se cobró.");
        }

        if (folio.Serie != SerieFolio.Ticket)
        {
            throw new ArgumentException("Una venta usa folio de ticket (T-0000).", nameof(folio));
        }

        if (_renglones.Count == 0)
        {
            return Resultado.Falla("venta.sin-renglones", "Agrega al menos un producto antes de cobrar.");
        }

        var total = Total;
        Pago pago;
        switch (formaPago)
        {
            case Enumeraciones.FormaPago.Efectivo:
                if (recibido is not { } efectivo || efectivo < total)
                {
                    return Resultado.Falla("venta.efectivo-insuficiente", $"El efectivo recibido debe ser de al menos {total}.");
                }

                pago = new Pago(formaPago, total, efectivo, CalculadoraVenta.Cambio(total, efectivo));
                break;

            case Enumeraciones.FormaPago.Credito:
                var credito = PoliticaCredito.ValidarCliente(cliente);
                if (credito.EsFalla)
                {
                    return credito;
                }

                if (cliente!.Id != ClienteId)
                {
                    throw new ArgumentException("El cliente no es el de la venta.", nameof(cliente));
                }

                pago = new Pago(formaPago, total, Dinero.Cero, Dinero.Cero);
                break;

            default:
                pago = new Pago(formaPago, total, total, Dinero.Cero);
                break;
        }

        Folio = folio;
        FormaPago = formaPago;
        Pago = pago;
        Estado = EstadoVenta.Cobrada;
        CobradaUtc = ahoraUtc;
        return Resultado.Exito();
    }

    // RN-06: solo pasa a Cancelada, con motivo y autorización del Dueño.
    public Resultado Cancelar(string motivo, int autorizoId, DateTime ahoraUtc)
    {
        if (Estado != EstadoVenta.Cobrada)
        {
            return Resultado.Falla("venta.no-cancelable", "Solo se cancela una venta cobrada. Una venta sin cobrar se descarta.");
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            return Resultado.Falla("venta.cancelar-sin-motivo", "Escribe el motivo de la cancelación.");
        }

        Estado = EstadoVenta.Cancelada;
        MotivoCancelacion = motivo.Trim();
        CanceladaAutorizadaPor = autorizoId;
        CanceladaUtc = ahoraUtc;
        return Resultado.Exito();
    }

    public void VincularPedido(int pedidoId) => PedidoId = pedidoId;

    private static Resultado NoEditable() =>
        Resultado.Falla("venta.no-editable", "Esta venta ya se cobró y no se puede cambiar.");

    private RenglonVenta PropioRenglon(RenglonVenta renglon) =>
        _renglones.Contains(renglon) ? renglon : throw new ArgumentException("El renglón no es de esta venta.", nameof(renglon));
}

public sealed class RenglonVenta : Entidad
{
    private RenglonVenta()
    {
    }

    internal RenglonVenta(int productoId, string nombreProducto, Cantidad cantidad, Dinero precioUnitario, bool precioManual)
    {
        ProductoId = productoId;
        NombreProducto = nombreProducto;
        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
        PrecioManual = precioManual;
    }

    public int ProductoId { get; private set; }

    // Se guarda el nombre para que el ticket no cambie si después se renombra el producto.
    public string NombreProducto { get; private set; } = string.Empty;

    public Cantidad Cantidad { get; private set; }

    public Dinero PrecioUnitario { get; private set; }

    public bool PrecioManual { get; private set; }

    public Dinero Importe => CalculadoraVenta.Importe(Cantidad, PrecioUnitario);

    internal void CambiarCantidad(Cantidad cantidad)
    {
        if (cantidad.Unidad != Cantidad.Unidad)
        {
            throw new ArgumentException("La unidad no coincide con la del producto.", nameof(cantidad));
        }

        Cantidad = cantidad;
    }

    internal void FijarPrecioManual(Dinero precio)
    {
        PrecioUnitario = precio;
        PrecioManual = true;
    }
}

public sealed class Pago
{
    private Pago()
    {
    }

    public Pago(FormaPago formaPago, Dinero monto, Dinero recibido, Dinero cambio)
    {
        FormaPago = formaPago;
        Monto = monto;
        Recibido = recibido;
        Cambio = cambio;
    }

    public FormaPago FormaPago { get; private set; }

    public Dinero Monto { get; private set; }

    public Dinero Recibido { get; private set; }

    public Dinero Cambio { get; private set; }
}
