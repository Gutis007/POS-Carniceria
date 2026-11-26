using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// D-26 y RNF-04: el PIN nunca se guarda en texto. Formato: <c>pbkdf2-sha256$iteraciones$sal$hash</c>.
/// </summary>
public static class ProtectorPin
{
    private const string Prefijo = "pbkdf2-sha256";
    private const int Iteraciones = 100_000;
    private const int BytesSal = 16;
    private const int BytesHash = 32;

    public static string Proteger(string pin)
    {
        var sal = RandomNumberGenerator.GetBytes(BytesSal);
        var hash = Derivar(pin, sal, Iteraciones);
        return string.Join('$', Prefijo, Iteraciones.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(sal), Convert.ToBase64String(hash));
    }

    public static bool Verificar(string pin, string guardado)
    {
        var partes = guardado.Split('$');
        if (partes.Length != 4 || partes[0] != Prefijo || !int.TryParse(partes[1], CultureInfo.InvariantCulture, out var iteraciones))
        {
            return false;
        }

        var esperado = Convert.FromBase64String(partes[3]);
        var calculado = Derivar(pin, Convert.FromBase64String(partes[2]), iteraciones);
        return CryptographicOperations.FixedTimeEquals(calculado, esperado);
    }

    private static byte[] Derivar(string pin, byte[] sal, int iteraciones) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin), sal, iteraciones, HashAlgorithmName.SHA256, BytesHash);
}
