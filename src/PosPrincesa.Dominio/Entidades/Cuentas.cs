using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

/// <summary>Saldo por cobrar de una venta a crédito (RF-34).</summary>
public sealed class CuentaPorCobrar : Entidad
{
    private CuentaPorCobrar()
    {
    }

    public int VentaId { get; private set; }

    // Referencia a la venta para guardar ambas en la misma transacción, aunque la venta aún no tenga Id.
    public Venta Venta { get; private set; } = null!;

    public Folio FolioVenta { get; private set; }

    public int ClienteId { get; private set; }

    public DateTime FechaVentaUtc { get; private set; }

    public Dinero MontoOriginal { get; private set; }

    public Dinero Saldo { get; private set; }

    public DateOnly Vencimiento { get; private set; }

    public bool EstaSaldada => Saldo.EsCero;

    /// <param name="fechaVentaLocal">Fecha local de la venta, para calcular el vencimiento (RN-09).</param>
    public static CuentaPorCobrar Crear(Venta venta, Cliente cliente, DateOnly fechaVentaLocal)
    {
        if (venta.Estado != EstadoVenta.Cobrada || venta.FormaPago != FormaPago.Credito || venta.Folio is not { } folio)
        {
            throw new ArgumentException("Solo una venta cobrada a crédito genera cuenta por cobrar.", nameof(venta));
        }

        if (venta.ClienteId != cliente.Id)
        {
            throw new ArgumentException("El cliente no es el de la venta.", nameof(cliente));
        }

        // D-11: el saldo a favor del cliente se aplica a su nueva venta a crédito.
        var usado = cliente.UsarSaldoAFavor(venta.Total);

        return new CuentaPorCobrar
        {
            Venta = venta,
            VentaId = venta.Id,
            FolioVenta = folio,
            ClienteId = cliente.Id,
            FechaVentaUtc = venta.CobradaUtc!.Value,
            MontoOriginal = venta.Total,
            Saldo = venta.Total - usado,
            Vencimiento = ClasificadorCuenta.CalcularVencimiento(fechaVentaLocal, cliente.PlazoDias),
        };
    }

    // RN-09
    public EstadoCuenta Clasificar(DateOnly hoyLocal, int umbralDias) =>
        ClasificadorCuenta.Clasificar(Vencimiento, hoyLocal, umbralDias);

    internal void Abonar(Dinero monto)
    {
        if (monto > Saldo)
        {
            throw new InvalidOperationException("El abono a un ticket no puede pasar de su saldo.");
        }

        Saldo -= monto;
    }
}

public sealed class Abono : Entidad
{
    private readonly List<AplicacionAbono> _aplicaciones = [];

    private Abono()
    {
    }

    /// <summary>D-61: folio A-0000, consecutivo y único (RN-07).</summary>
    public Folio Folio { get; private set; }

    public int ClienteId { get; private set; }

    public Dinero Monto { get; private set; }

    public FormaPago FormaPago { get; private set; }

    public int UsuarioId { get; private set; }

    public int? TurnoId { get; private set; }

    public DateTime FechaUtc { get; private set; }

    public IReadOnlyList<AplicacionAbono> Aplicaciones => _aplicaciones;

    /// <summary>D-11: parte del abono que quedó como saldo a favor del cliente.</summary>
    public Dinero SaldoAFavorGenerado { get; private set; }

    /// <summary>Registra el abono y lo reparte entre los tickets del cliente (RN-18).</summary>
    public static Resultado<Abono> Registrar(
        Cliente cliente,
        Dinero monto,
        FormaPago formaPago,
        int usuarioId,
        int? turnoId,
        DateTime ahoraUtc,
        IEnumerable<CuentaPorCobrar> cuentasDelCliente,
        Folio folio)
    {
        if (folio.Serie != SerieFolio.Abono)
        {
            throw new ArgumentException("Un abono usa folio de abono (A-0000).", nameof(folio));
        }

        if (formaPago == FormaPago.Credito)
        {
            return Resultado.Falla<Abono>("abono.forma-pago", "Un abono se paga en efectivo, con tarjeta o por transferencia.");
        }

        var cuentas = cuentasDelCliente.ToList();
        if (cuentas.Any(c => c.ClienteId != cliente.Id))
        {
            throw new ArgumentException("Hay cuentas de otro cliente.", nameof(cuentasDelCliente));
        }

        var reparto = AplicadorAbonos.Repartir(monto, cuentas);
        if (reparto.EsFalla)
        {
            return Resultado<Abono>.DesdeFalla(reparto);
        }

        var abono = new Abono
        {
            Folio = folio,
            ClienteId = cliente.Id,
            Monto = monto,
            FormaPago = formaPago,
            UsuarioId = usuarioId,
            TurnoId = turnoId,
            FechaUtc = ahoraUtc,
            SaldoAFavorGenerado = reparto.Valor.SaldoAFavor,
        };

        foreach (var (cuenta, aplicado) in reparto.Valor.Aplicaciones)
        {
            cuenta.Abonar(aplicado);
            abono._aplicaciones.Add(new AplicacionAbono(cuenta, aplicado));
        }

        if (reparto.Valor.SaldoAFavor.EsPositivo)
        {
            cliente.AgregarSaldoAFavor(reparto.Valor.SaldoAFavor);
        }

        return Resultado.Exito(abono);
    }
}

public sealed class AplicacionAbono : Entidad
{
    private AplicacionAbono()
    {
    }

    internal AplicacionAbono(CuentaPorCobrar cuenta, Dinero monto)
    {
        Cuenta = cuenta;
        Monto = monto;
    }

    public CuentaPorCobrar Cuenta { get; private set; } = null!;

    public Dinero Monto { get; private set; }
}
