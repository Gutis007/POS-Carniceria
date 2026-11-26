using System.Globalization;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public static class ValidadorCantidad
{
    // RN-12
    public static Resultado<Cantidad> Validar(decimal valor, UnidadVenta unidad, decimal maximoKg)
    {
        if (valor <= 0m)
        {
            return Resultado.Falla<Cantidad>("cantidad.no-positiva", "La cantidad debe ser mayor que 0.");
        }

        if (unidad == UnidadVenta.Pieza)
        {
            return valor == decimal.Truncate(valor)
                ? Resultado.Exito(Cantidad.SinValidar(valor, unidad))
                : Resultado.Falla<Cantidad>(
                    "cantidad.piezas-con-decimales",
                    $"Este producto se vende por pieza. Escribe un número entero de piezas, no {Texto(valor)}.");
        }

        if (decimal.Round(valor, 3) != valor)
        {
            return Resultado.Falla<Cantidad>(
                "cantidad.demasiados-decimales",
                "Escribe los kilos con 3 decimales como máximo, por ejemplo 1.250 kg.");
        }

        if (valor > maximoKg)
        {
            var mensaje = $"{Texto(valor)} kg pasa el máximo de {Texto(maximoKg)} kg por renglón.";
            if (Sugerencia(valor, maximoKg) is { } sugerida)
            {
                mensaje += $" ¿Quisiste escribir {sugerida.ToString("0.000", CultureInfo.InvariantCulture)} kg?";
            }

            return Resultado.Falla<Cantidad>("cantidad.sobre-maximo", mensaje);
        }

        return Resultado.Exito(Cantidad.SinValidar(valor, unidad));
    }

    // El error típico es olvidar el punto decimal: "125" en lugar de "1.25". Se propone el valor con
    // un solo dígito entero, como en el ejemplo de CLAUDE.md (125 kg → 1.250 kg).
    private static decimal? Sugerencia(decimal valor, decimal maximoKg)
    {
        var digitosEnteros = decimal.Truncate(valor).ToString(CultureInfo.InvariantCulture).Length;
        var sugerida = valor;
        for (var i = 1; i < digitosEnteros; i++)
        {
            sugerida /= 10m;
        }

        var valida = sugerida > 0m && sugerida <= maximoKg && decimal.Round(sugerida, 3) == sugerida;
        return valida && sugerida != valor ? sugerida : null;
    }

    private static string Texto(decimal valor) => valor.ToString("0.###", CultureInfo.InvariantCulture);
}
