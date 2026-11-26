using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PosPrincesa.Infraestructura.Peso;

/// <summary>
/// D-111: entiende lo que manda una báscula por puerto serie. No se conoce todavía el protocolo de la báscula real
/// (Q-41), así que se acepta lo común: un renglón con un número y su unidad, por ejemplo "ST,GS,+  1.250kg",
/// "  1,250 kg", "1250 g" o "W 2.75 lb". "US" (inestable) o "M" (en movimiento) marcan que el peso todavía se mueve.
/// </summary>
public static partial class InterpreteBascula
{
    private const decimal KilosPorLibra = 0.45359237m;
    private const decimal KilosPorOnza = 0.028349523125m;

    public static (decimal? Kilos, bool Estable) Interpretar(string renglon)
    {
        var m = Numero().Match(renglon);
        if (!m.Success)
        {
            return (null, false);
        }

        var texto = m.Groups["n"].Value.Replace(" ", string.Empty, StringComparison.Ordinal).Replace(',', '.');
        if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor))
        {
            return (null, false);
        }

        if (m.Groups["s"].Value == "-")
        {
            valor = -valor;
        }

        var kilos = m.Groups["u"].Value.ToLowerInvariant() switch
        {
            "g" => valor / 1000m,
            "lb" => valor * KilosPorLibra,
            "oz" => valor * KilosPorOnza,
            _ => valor,
        };
        var inestable = Inestable().IsMatch(renglon);
        return (decimal.Round(kilos, 3, MidpointRounding.AwayFromZero), !inestable);
    }

    /// <summary>"P\r\n" o "\x05" escritos en Ajustes → los bytes que se mandan a la báscula.</summary>
    public static byte[] Comando(string? comando)
    {
        if (string.IsNullOrEmpty(comando))
        {
            return [];
        }

        var bytes = new List<byte>();
        for (var i = 0; i < comando.Length; i++)
        {
            if (comando[i] == '\\' && i + 1 < comando.Length)
            {
                var siguiente = comando[i + 1];
                if (siguiente is 'r' or 'n' or 't' or '\\')
                {
                    bytes.Add(siguiente switch { 'r' => (byte)'\r', 'n' => (byte)'\n', 't' => (byte)'\t', _ => (byte)'\\' });
                    i++;
                    continue;
                }

                if (siguiente == 'x' && i + 3 < comando.Length
                    && byte.TryParse(comando.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
                {
                    bytes.Add(hex);
                    i += 3;
                    continue;
                }
            }

            bytes.AddRange(Encoding.ASCII.GetBytes(comando[i].ToString()));
        }

        return [.. bytes];
    }

    [GeneratedRegex(@"(?<s>[-+])?\s*(?<n>\d[\d ]*(?:[.,]\d+)?)\s*(?<u>kg|lb|oz|g)?", RegexOptions.IgnoreCase)]
    private static partial Regex Numero();

    [GeneratedRegex(@"\b(US|M)\b")]
    private static partial Regex Inestable();
}
