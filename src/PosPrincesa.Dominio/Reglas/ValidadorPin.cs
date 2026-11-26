using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Dominio.Reglas;

public static class ValidadorPin
{
    public const int Longitud = 4;

    // PIN de 4 números (CLAUDE.md, sección 5).
    public static Resultado Validar(string? pin) =>
        pin is { Length: Longitud } && pin.All(char.IsAsciiDigit)
            ? Resultado.Exito()
            : Resultado.Falla("pin.formato", "El PIN son 4 números.");

    public static Resultado ValidarNuevo(string? pin, string? confirmacion)
    {
        var formato = Validar(pin);
        if (formato.EsFalla)
        {
            return formato;
        }

        return pin == confirmacion
            ? Resultado.Exito()
            : Resultado.Falla("pin.no-coincide", "Los dos PIN no son iguales. Escríbelo otra vez.");
    }
}
