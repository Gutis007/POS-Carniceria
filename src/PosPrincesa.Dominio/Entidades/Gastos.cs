using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

public sealed class CategoriaGasto : Entidad
{
    private CategoriaGasto()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public bool Activa { get; private set; }

    public static Resultado<CategoriaGasto> Crear(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla<CategoriaGasto>("categoria-gasto.sin-nombre", "Escribe el nombre de la categoría de gasto.");
        }

        return Resultado.Exito(new CategoriaGasto { Nombre = nombre.Trim(), Activa = true });
    }

    public Resultado Renombrar(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla("categoria-gasto.sin-nombre", "Escribe el nombre de la categoría de gasto.");
        }

        Nombre = nombre.Trim();
        return Resultado.Exito();
    }

    public void Desactivar() => Activa = false;

    public void Activar() => Activa = true;
}

public sealed class Gasto : Entidad
{
    private Gasto()
    {
    }

    public int CategoriaGastoId { get; private set; }

    public Dinero Monto { get; private set; }

    public FormaPago FormaPago { get; private set; }

    public string? Proveedor { get; private set; }

    public string? Comprobante { get; private set; }

    public string? Nota { get; private set; }

    public int UsuarioId { get; private set; }

    public int? TurnoId { get; private set; }

    public DateTime FechaUtc { get; private set; }

    public static Resultado<Gasto> Registrar(
        int categoriaGastoId,
        Dinero monto,
        FormaPago formaPago,
        int usuarioId,
        int? turnoId,
        DateTime ahoraUtc,
        string? proveedor = null,
        string? comprobante = null,
        string? nota = null)
    {
        if (!monto.EsPositivo)
        {
            return Resultado.Falla<Gasto>("gasto.no-positivo", "El gasto debe ser mayor que $0.00.");
        }

        return Resultado.Exito(new Gasto
        {
            CategoriaGastoId = categoriaGastoId,
            Monto = monto,
            FormaPago = formaPago,
            UsuarioId = usuarioId,
            TurnoId = turnoId,
            FechaUtc = ahoraUtc,
            Proveedor = Limpio(proveedor),
            Comprobante = Limpio(comprobante),
            Nota = Limpio(nota),
        });
    }

    private static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

/// <summary>Gasto que se repite (renta, servicios, sueldos). Nuevo: no está en el diagrama de clases.</summary>
public sealed class GastoRecurrente : Entidad
{
    private GastoRecurrente()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public int CategoriaGastoId { get; private set; }

    public Dinero Monto { get; private set; }

    /// <summary>El monto es un estimado (por ejemplo la luz); el real se captura al pagar.</summary>
    public bool Aproximado { get; private set; }

    public FrecuenciaGasto Frecuencia { get; private set; }

    public int Dia { get; private set; }

    public int AvisarDiasAntes { get; private set; }

    /// <summary>D-70: forma de pago con que se suele pagar; se propone al pagarlo.</summary>
    public FormaPago FormaPagoHabitual { get; private set; }

    public string? Proveedor { get; private set; }

    /// <summary>Fecha del siguiente pago (D-70); avanza al confirmar cada pago (P-05).</summary>
    public DateOnly ProximoPago { get; private set; }

    public bool Activo { get; private set; } = true;

    /// <param name="hoyLocal">Para calcular el primer pago: el primero que cae hoy o después.</param>
    public static Resultado<GastoRecurrente> Crear(
        string nombre, int categoriaGastoId, Dinero monto, bool aproximado, FrecuenciaGasto frecuencia, int dia, int avisarDiasAntes,
        FormaPago formaPagoHabitual = FormaPago.Efectivo, string? proveedor = null, DateOnly? hoyLocal = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla<GastoRecurrente>("recurrente.sin-nombre", "Escribe el nombre del gasto recurrente.");
        }

        if (!monto.EsPositivo)
        {
            return Resultado.Falla<GastoRecurrente>("recurrente.monto", "El monto debe ser mayor que $0.00.");
        }

        if (avisarDiasAntes < 0)
        {
            return Resultado.Falla<GastoRecurrente>("recurrente.aviso", "Los días de aviso no pueden ser negativos.");
        }

        var diaValido = CalendarioGasto.ValidarDia(frecuencia, dia);
        if (diaValido.EsFalla)
        {
            return Resultado<GastoRecurrente>.DesdeFalla(diaValido);
        }

        if (formaPagoHabitual == FormaPago.Credito)
        {
            return Resultado.Falla<GastoRecurrente>("recurrente.forma-pago", "Un gasto se paga en efectivo, con tarjeta o por transferencia.");
        }

        return Resultado.Exito(new GastoRecurrente
        {
            Nombre = nombre.Trim(),
            CategoriaGastoId = categoriaGastoId,
            Monto = monto,
            Aproximado = aproximado,
            Frecuencia = frecuencia,
            Dia = dia,
            AvisarDiasAntes = avisarDiasAntes,
            FormaPagoHabitual = formaPagoHabitual,
            Proveedor = string.IsNullOrWhiteSpace(proveedor) ? null : proveedor.Trim(),
            ProximoPago = CalendarioGasto.SiguientePago(frecuencia, dia, hoyLocal ?? DateOnly.MinValue),
        });
    }

    // PENDIENTE-CONFIRMAR (P-05): no se registra solo; se confirma al pagarlo, con el monto real.
    // Al confirmarlo, el siguiente pago avanza un periodo (D-70).
    public Resultado<Gasto> ConfirmarPago(Dinero montoReal, FormaPago formaPago, int usuarioId, int? turnoId, DateTime ahoraUtc)
    {
        var gasto = Gasto.Registrar(CategoriaGastoId, montoReal, formaPago, usuarioId, turnoId, ahoraUtc, proveedor: Proveedor, nota: Nombre);
        if (gasto.EsExito)
        {
            ProximoPago = CalendarioGasto.PagoPosterior(Frecuencia, Dia, ProximoPago);
        }

        return gasto;
    }
}
