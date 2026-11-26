using System.IO.Ports;
using System.Text;

namespace PosPrincesa.Infraestructura.Peso;

/// <summary>Lo que hace falta del puerto serie; las pruebas lo sustituyen por una báscula falsa.</summary>
public interface IPuertoSerial
{
    IReadOnlyList<string> Puertos();

    /// <summary>Abre el puerto, manda el comando (si hay) y devuelve el primer renglón que llegue, o null si no llega nada.</summary>
    string? Consultar(string puerto, int baudios, byte[] comando, TimeSpan espera);
}

/// <summary>D-111: System.IO.Ports (MIT), 8 bits, sin paridad, 1 bit de parada, lo más común en básculas.</summary>
public sealed class PuertoSerialWindows : IPuertoSerial
{
    public IReadOnlyList<string> Puertos() => [.. SerialPort.GetPortNames().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    public string? Consultar(string puerto, int baudios, byte[] comando, TimeSpan espera)
    {
        using var serie = new SerialPort(puerto, baudios, Parity.None, 8, StopBits.One)
        {
            Encoding = Encoding.ASCII,
            ReadTimeout = 100,
            WriteTimeout = 500,
        };
        serie.Open();
        serie.DiscardInBuffer();
        if (comando.Length > 0)
        {
            serie.Write(comando, 0, comando.Length);
        }

        // Se junta lo que llegue hasta tener un renglón completo; una báscula que manda sin parar repite el peso.
        var recibido = new StringBuilder();
        var limite = DateTime.UtcNow + espera;
        while (DateTime.UtcNow < limite)
        {
            try
            {
                recibido.Append(serie.ReadExisting());
            }
            catch (TimeoutException)
            {
            }

            var texto = recibido.ToString();
            var renglones = texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            var completos = texto.EndsWith('\r') || texto.EndsWith('\n') ? renglones : renglones.SkipLast(1).ToArray();
            if (completos.LastOrDefault(r => r.Any(char.IsDigit)) is { } renglon)
            {
                return renglon;
            }

            Thread.Sleep(30);
        }

        var resto = recibido.ToString().Trim();
        return resto.Length > 0 ? resto : null;
    }
}
