using System.Globalization;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>Lee montos como los escribe la gente: "5560", "5,560.50", "$500".</summary>
public static class LectorDinero
{
    public static bool Intentar(string? texto, out Dinero monto)
    {
        monto = Dinero.Cero;
        var limpio = (texto ?? string.Empty).Replace("$", string.Empty, StringComparison.Ordinal).Trim();
        if (limpio.Length == 0
            || !decimal.TryParse(limpio, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var valor)
            || decimal.Round(valor, 2) != valor)
        {
            return false;
        }

        monto = Dinero.Pesos(valor);
        return true;
    }
}
