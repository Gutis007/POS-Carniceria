using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

/// <summary>Pedido: Pendiente → Surtido o Cancelado (con motivo). Solo se edita mientras está pendiente.</summary>
public sealed class Pedido : Entidad
{
    private readonly List<RenglonPedido> _renglones = [];

    private Pedido()
    {
    }

    public Folio Folio { get; private set; }

    public int ClienteId { get; private set; }

    public DateTime EntregaUtc { get; private set; }

    public string? Nota { get; private set; }

    public EstadoPedido Estado { get; private set; }

    public int UsuarioId { get; private set; }

    public DateTime CreadoUtc { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    public int? VentaId { get; private set; }

    public IReadOnlyList<RenglonPedido> Renglones => _renglones;

    public Dinero Total => Dinero.Suma(_renglones.Select(r => r.Importe));

    /// <param name="folio">Folio P-0000 generado en la misma transacción (RN-07).</param>
    public static Pedido Crear(Folio folio, int clienteId, DateTime entregaUtc, string? nota, int usuarioId, DateTime ahoraUtc)
    {
        if (folio.Serie != SerieFolio.Pedido)
        {
            throw new ArgumentException("Un pedido usa folio de pedido (P-0000).", nameof(folio));
        }

        return new Pedido
        {
            Folio = folio,
            ClienteId = clienteId,
            EntregaUtc = entregaUtc,
            Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim(),
            Estado = EstadoPedido.Pendiente,
            UsuarioId = usuarioId,
            CreadoUtc = ahoraUtc,
        };
    }

    /// <param name="precioVigente">Precio de <see cref="CalculadoraPrecio"/> al capturar el renglón.</param>
    // RN-19. PENDIENTE-CONFIRMAR (P-01): un renglón nuevo, también al editar, usa el precio vigente del día.
    public Resultado<RenglonPedido> AgregarRenglon(int productoId, string nombreProducto, Cantidad cantidad, Dinero precioVigente)
    {
        if (Estado != EstadoPedido.Pendiente)
        {
            return Resultado<RenglonPedido>.DesdeFalla(NoEditable());
        }

        var renglon = new RenglonPedido(productoId, nombreProducto, cantidad, precioVigente);
        _renglones.Add(renglon);
        return Resultado.Exito(renglon);
    }

    // PENDIENTE-CONFIRMAR (P-01): los renglones existentes conservan su precio.
    public Resultado CambiarCantidad(RenglonPedido renglon, Cantidad cantidad)
    {
        if (Estado != EstadoPedido.Pendiente)
        {
            return NoEditable();
        }

        PropioRenglon(renglon).CambiarCantidad(cantidad);
        return Resultado.Exito();
    }

    public Resultado QuitarRenglon(RenglonPedido renglon)
    {
        if (Estado != EstadoPedido.Pendiente)
        {
            return NoEditable();
        }

        _renglones.Remove(PropioRenglon(renglon));
        return Resultado.Exito();
    }

    public Resultado CambiarEntrega(DateTime entregaUtc, string? nota)
    {
        if (Estado != EstadoPedido.Pendiente)
        {
            return NoEditable();
        }

        EntregaUtc = entregaUtc;
        Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        return Resultado.Exito();
    }

    public Resultado Cancelar(string motivo)
    {
        if (Estado != EstadoPedido.Pendiente)
        {
            return NoEditable();
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            return Resultado.Falla("pedido.cancelar-sin-motivo", "Escribe el motivo de la cancelación del pedido.");
        }

        Estado = EstadoPedido.Cancelado;
        MotivoCancelacion = motivo.Trim();
        return Resultado.Exito();
    }

    /// <summary>RF-33: al cobrar el ticket del pedido, el pedido queda Surtido y ligado a la venta.</summary>
    public Resultado MarcarSurtido(int ventaId)
    {
        if (Estado != EstadoPedido.Pendiente)
        {
            return NoEditable();
        }

        Estado = EstadoPedido.Surtido;
        VentaId = ventaId;
        return Resultado.Exito();
    }

    private Resultado NoEditable() => Resultado.Falla(
        "pedido.no-pendiente",
        $"El pedido {Folio} ya está {(Estado == EstadoPedido.Surtido ? "surtido" : "cancelado")} y no se puede cambiar.");

    private RenglonPedido PropioRenglon(RenglonPedido renglon) =>
        _renglones.Contains(renglon) ? renglon : throw new ArgumentException("El renglón no es de este pedido.", nameof(renglon));
}

public sealed class RenglonPedido : Entidad
{
    private RenglonPedido()
    {
    }

    internal RenglonPedido(int productoId, string nombreProducto, Cantidad cantidad, Dinero precioFijado)
    {
        ProductoId = productoId;
        NombreProducto = nombreProducto;
        Cantidad = cantidad;
        PrecioFijado = precioFijado;
    }

    public int ProductoId { get; private set; }

    public string NombreProducto { get; private set; } = string.Empty;

    public Cantidad Cantidad { get; private set; }

    // RN-19: no cambia aunque cambie el catálogo.
    public Dinero PrecioFijado { get; private set; }

    public Dinero Importe => CalculadoraVenta.Importe(Cantidad, PrecioFijado);

    internal void CambiarCantidad(Cantidad cantidad)
    {
        if (cantidad.Unidad != Cantidad.Unidad)
        {
            throw new ArgumentException("La unidad no coincide con la del producto.", nameof(cantidad));
        }

        Cantidad = cantidad;
    }
}
