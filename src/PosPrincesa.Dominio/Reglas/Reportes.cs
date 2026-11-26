using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public enum TipoPeriodo
{
    Dia,
    Semana,
    Mes,
    Rango,
}

/// <summary>
/// RF-55: periodo de un reporte en días locales, con los dos extremos incluidos. La semana va de lunes
/// a domingo, como el prototipo ("26 oct al 1 nov"); D-78.
/// </summary>
public readonly record struct PeriodoReporte(TipoPeriodo Tipo, DateOnly Desde, DateOnly Hasta)
{
    public int Dias => Hasta.DayNumber - Desde.DayNumber + 1;

    public static PeriodoReporte Del(TipoPeriodo tipo, DateOnly referencia) => tipo switch
    {
        TipoPeriodo.Dia => new(tipo, referencia, referencia),
        TipoPeriodo.Semana => Semana(referencia),
        TipoPeriodo.Mes => new(tipo, new DateOnly(referencia.Year, referencia.Month, 1),
            new DateOnly(referencia.Year, referencia.Month, DateTime.DaysInMonth(referencia.Year, referencia.Month))),
        _ => throw new ArgumentException("Un rango se crea con Rango(desde, hasta).", nameof(tipo)),
    };

    public static PeriodoReporte Rango(DateOnly desde, DateOnly hasta) =>
        desde <= hasta ? new(TipoPeriodo.Rango, desde, hasta) : new(TipoPeriodo.Rango, hasta, desde);

    private static PeriodoReporte Semana(DateOnly referencia)
    {
        var desdeLunes = ((int)referencia.DayOfWeek + 6) % 7;
        var lunes = referencia.AddDays(-desdeLunes);
        return new(TipoPeriodo.Semana, lunes, lunes.AddDays(6));
    }

    /// <summary>RF-59: el periodo anterior del mismo tipo; un rango, los mismos días justo antes.</summary>
    public PeriodoReporte Anterior() => Tipo switch
    {
        TipoPeriodo.Mes => Del(TipoPeriodo.Mes, Desde.AddMonths(-1)),
        TipoPeriodo.Rango => new(TipoPeriodo.Rango, Desde.AddDays(-Dias), Desde.AddDays(-1)),
        _ => Del(Tipo, Desde.AddDays(-Dias)),
    };

    /// <summary>El periodo siguiente o anterior para las flechas de la pantalla.</summary>
    public PeriodoReporte Mover(int pasos) => Tipo switch
    {
        TipoPeriodo.Mes => Del(TipoPeriodo.Mes, Desde.AddMonths(pasos)),
        TipoPeriodo.Rango => new(TipoPeriodo.Rango, Desde.AddDays(Dias * pasos), Hasta.AddDays(Dias * pasos)),
        _ => Del(Tipo, Desde.AddDays(Dias * pasos)),
    };

    public IEnumerable<DateOnly> CadaDia()
    {
        for (var dia = Desde; dia <= Hasta; dia = dia.AddDays(1))
        {
            yield return dia;
        }
    }
}

/// <summary>Columnas de "Antigüedad de los saldos" (pantalla 04c).</summary>
public enum AntiguedadSaldo
{
    AlCorriente,
    PorVencer,
    Vencido1a7,
    VencidoMasDe7,
}

public static class ClasificadorAntiguedad
{
    // Pantalla 04c sobre RN-09: Al corriente, Por vencer, vencido de 1 a 7 días y vencido más de 7 días.
    public static AntiguedadSaldo Clasificar(DateOnly vencimiento, DateOnly hoyLocal, int umbralDias)
    {
        var estado = ClasificadorCuenta.Clasificar(vencimiento, hoyLocal, umbralDias);
        if (estado != EstadoCuenta.Vencida)
        {
            return estado == EstadoCuenta.PorVencer ? AntiguedadSaldo.PorVencer : AntiguedadSaldo.AlCorriente;
        }

        return DiasDeAtraso(vencimiento, hoyLocal) <= 7 ? AntiguedadSaldo.Vencido1a7 : AntiguedadSaldo.VencidoMasDe7;
    }

    // RN-09: un ticket que vence hoy no está atrasado; al día siguiente lleva 1 día.
    public static int DiasDeAtraso(DateOnly vencimiento, DateOnly hoyLocal) => Math.Max(0, hoyLocal.DayNumber - vencimiento.DayNumber);
}

/// <summary>Ingresos y egresos de un día, para la gráfica de RF-57.</summary>
public readonly record struct MovimientoDia(DateOnly Dia, Dinero Ingresos, Dinero Egresos);

/// <summary>RF-57 y RF-59: promedio de ingresos por día, el mejor día y el más flojo.</summary>
public sealed record EstadisticaDias(Dinero PromedioIngresos, MovimientoDia? MejorDia, MovimientoDia? PeorDia)
{
    public static EstadisticaDias De(IReadOnlyList<MovimientoDia> dias)
    {
        if (dias.Count == 0)
        {
            return new EstadisticaDias(Dinero.Cero, null, null);
        }

        // RN-02: redondeo comercial al centavo.
        var promedio = Dinero.Pesos(Math.Round(dias.Sum(d => d.Ingresos.Valor) / dias.Count, 2, MidpointRounding.AwayFromZero));

        // Con empate gana el primer día. Sin ingresos no hay mejor día que marcar.
        MovimientoDia? mejor = dias.Any(d => d.Ingresos.EsPositivo) ? dias.MaxBy(d => d.Ingresos.Valor) : null;
        MovimientoDia? peor = dias.Count > 1 ? dias.MinBy(d => d.Ingresos.Valor) : null;
        return new EstadisticaDias(promedio, mejor, peor);
    }
}

public static class CalculadoraReportes
{
    /// <summary>Descuento como porcentaje del subtotal, con un decimal (pantalla 04d: "12 %").</summary>
    public static decimal PorcentajeDescuento(Dinero descuento, Dinero subtotal) =>
        subtotal.EsPositivo ? Math.Round(descuento.Valor * 100m / subtotal.Valor, 1, MidpointRounding.AwayFromZero) : 0m;

    /// <summary>RF-59: cambio contra el periodo anterior, en porcentaje entero. Sin base no hay comparación.</summary>
    public static int? CambioPorcentual(Dinero actual, Dinero anterior) =>
        anterior.EsPositivo ? (int)Math.Round((actual.Valor - anterior.Valor) * 100m / anterior.Valor, 0, MidpointRounding.AwayFromZero) : null;
}

/// <summary>Gasto anterior de la misma categoría, con su día local.</summary>
public readonly record struct GastoDelDia(DateOnly Dia, Dinero Monto);

public static class DetectorGastosInusuales
{
    /// <summary>D-92 (Q-38): las 4 semanas antes del día del gasto, sin contar ese día.</summary>
    public const int DiasDeReferencia = 28;

    // D-92 (Q-38): fuera de lo habitual = más del doble del promedio de su categoría en las 4 semanas
    // anteriores. Sin gastos previos de esa categoría no hay con qué comparar y no se avisa.
    public static Dinero? Promedio(DateOnly dia, IEnumerable<GastoDelDia> anterioresDeLaCategoria)
    {
        var desde = dia.AddDays(-DiasDeReferencia);
        var previos = anterioresDeLaCategoria.Where(g => g.Dia >= desde && g.Dia < dia).Select(g => g.Monto.Valor).ToList();
        return previos.Count == 0 ? null : Dinero.Pesos(Math.Round(previos.Average(), 2, MidpointRounding.AwayFromZero));
    }

    public static bool EsFueraDeLoHabitual(Dinero monto, Dinero? promedio) =>
        promedio is { } p && monto.Valor > p.Valor * 2m;
}
