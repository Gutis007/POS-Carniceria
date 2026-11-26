using System.Globalization;
using System.Text;

namespace PosPrincesa.Dominio.Reglas;

public static class BuscadorTexto
{
    // RN-16: sin mayúsculas ni acentos; "Peña" y "pena" son iguales.
    public static string Normalizar(string texto)
    {
        var descompuesto = texto.Trim().Normalize(NormalizationForm.FormD);
        var limpio = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                limpio.Append(caracter);
            }
        }

        return limpio.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    // RN-16: coincidencia parcial en cualquiera de los campos; "121" encuentra "T-0121".
    public static bool Coincide(string consulta, params string?[] campos)
    {
        var buscado = Normalizar(consulta);
        if (buscado.Length == 0)
        {
            return true;
        }

        return campos.Any(c => c is not null && Normalizar(c).Contains(buscado, StringComparison.Ordinal));
    }
}
