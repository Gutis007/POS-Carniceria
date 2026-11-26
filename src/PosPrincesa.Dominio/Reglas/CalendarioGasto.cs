using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Dominio.Reglas;

/// <summary>
/// D-70: fechas de pago de un gasto recurrente. Semanal: <c>dia</c> es el día de la semana (0 = domingo
/// … 6 = sábado). Quincenal: los días 15 y último de cada mes (<c>dia</c> no se usa). Mensual: <c>dia</c>
/// es el día del mes; si el mes es más corto, se paga el último día.
/// </summary>
public static class CalendarioGasto
{
    public static Resultado ValidarDia(FrecuenciaGasto frecuencia, int dia) => frecuencia switch
    {
        FrecuenciaGasto.Semanal when dia is < 0 or > 6 => Resultado.Falla("recurrente.dia", "Elige el día de la semana en que se paga."),
        FrecuenciaGasto.Mensual when dia is < 1 or > 31 => Resultado.Falla("recurrente.dia", "Escribe el día del mes en que se paga, del 1 al 31."),
        _ => Resultado.Exito(),
    };

    /// <summary>La primera fecha de pago que cae en <paramref name="desde"/> o después.</summary>
    public static DateOnly SiguientePago(FrecuenciaGasto frecuencia, int dia, DateOnly desde)
    {
        switch (frecuencia)
        {
            case FrecuenciaGasto.Semanal:
                var faltan = (dia - (int)desde.DayOfWeek + 7) % 7;
                return desde.AddDays(faltan);

            case FrecuenciaGasto.Quincenal:
                var quince = new DateOnly(desde.Year, desde.Month, 15);
                if (desde <= quince)
                {
                    return quince;
                }

                return new DateOnly(desde.Year, desde.Month, DateTime.DaysInMonth(desde.Year, desde.Month));

            default:
                var esteMes = DiaDelMes(desde.Year, desde.Month, dia);
                if (desde <= esteMes)
                {
                    return esteMes;
                }

                var siguiente = desde.AddMonths(1);
                return DiaDelMes(siguiente.Year, siguiente.Month, dia);
        }
    }

    /// <summary>El pago que sigue al de <paramref name="pagoActual"/>.</summary>
    public static DateOnly PagoPosterior(FrecuenciaGasto frecuencia, int dia, DateOnly pagoActual) =>
        SiguientePago(frecuencia, dia, pagoActual.AddDays(1));

    /// <summary>Días que faltan para el pago (negativo si ya pasó).</summary>
    public static int DiasParaPago(DateOnly fechaPago, DateOnly hoy) => fechaPago.DayNumber - hoy.DayNumber;

    /// <summary>RF-46: el recordatorio aparece cuando faltan <paramref name="avisarDiasAntes"/> días o menos (o ya pasó).</summary>
    public static bool EnAviso(DateOnly fechaPago, int avisarDiasAntes, DateOnly hoy) => DiasParaPago(fechaPago, hoy) <= avisarDiasAntes;

    private static DateOnly DiaDelMes(int anio, int mes, int dia) =>
        new(anio, mes, Math.Min(dia, DateTime.DaysInMonth(anio, mes)));
}
