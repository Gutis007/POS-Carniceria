using System.Globalization;
using System.Text;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Infraestructura.Impresion;

/// <summary>
/// Arma los bytes ESC/POS de un ticket (D-71, D-84) sin bibliotecas. Fuente A: 32 columnas en papel de
/// 58 mm y 48 en papel de 80 mm. Los acentos y la ñ van en la tabla de caracteres PC850.
/// </summary>
public static class TicketEscPos
{
    private const byte Esc = 0x1B;
    private const byte Gs = 0x1D;
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    static TicketEscPos() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static Encoding Pc850 => Encoding.GetEncoding(850);

    public static int Columnas(int anchoPapelMm) => anchoPapelMm >= 80 ? 48 : 32;

    public static byte[] Ticket(Ticket t, int anchoPapelMm)
    {
        var ancho = Columnas(anchoPapelMm);
        var b = new Constructor(ancho);
        b.Iniciar();
        if (t.AbrirCajon)
        {
            b.AbrirCajon();
        }

        b.Centrado(true);
        b.Grande(true);
        b.Linea(t.NombreNegocio);
        b.Grande(false);
        if (!string.IsNullOrWhiteSpace(t.Encabezado))
        {
            b.Parrafo(t.Encabezado);
        }

        b.Centrado(false);
        b.Separador();
        b.Columnas($"Folio {t.Folio}", t.FechaLocal.ToString("dd/MM/yyyy HH:mm", Invariante));
        b.Linea($"Atendió: {t.Cajero}");
        if (!string.IsNullOrWhiteSpace(t.Cliente))
        {
            b.Parrafo($"Cliente: {t.Cliente}");
        }

        b.Separador();
        foreach (var r in t.Renglones)
        {
            b.Parrafo(r.Producto);
            var unidad = r.Cantidad.Unidad == UnidadVenta.Kilo ? "kg" : "pza";
            b.Columnas($"  {r.Cantidad.Valor.ToString(r.Cantidad.Unidad == UnidadVenta.Kilo ? "0.000" : "0", Invariante)} {unidad} x {r.PrecioUnitario}", r.Importe.ToString());
        }

        b.Separador();
        if (t.Descuento.EsPositivo)
        {
            b.Columnas("Subtotal", t.Subtotal.ToString());
            b.Columnas("Descuento", $"-{t.Descuento}");
        }

        b.Negritas(true);
        b.AltoDoble(true);
        b.Columnas("TOTAL", t.Total.ToString());
        b.AltoDoble(false);
        b.Negritas(false);
        b.Columnas(t.FormaPago, t.Recibido.EsPositivo ? $"Recibí {t.Recibido}" : string.Empty);
        if (t.Cambio.EsPositivo)
        {
            b.Columnas("Cambio", t.Cambio.ToString());
        }

        if (!string.IsNullOrWhiteSpace(t.Pie))
        {
            b.Separador();
            b.Centrado(true);
            b.Parrafo(t.Pie);
            b.Centrado(false);
        }

        b.Cortar();
        return b.Bytes();
    }

    /// <summary>Texto libre: prueba de Ajustes y resumen de Reportes (D-81).</summary>
    public static byte[] Texto(IReadOnlyList<string> lineas, int anchoPapelMm)
    {
        var b = new Constructor(Columnas(anchoPapelMm));
        b.Iniciar();
        for (var i = 0; i < lineas.Count; i++)
        {
            b.Negritas(i == 0);
            b.Parrafo(lineas[i]);
        }

        b.Negritas(false);
        b.Cortar();
        return b.Bytes();
    }

    /// <summary>Corta un texto en renglones del ancho del papel, sin partir palabras si se puede.</summary>
    public static IReadOnlyList<string> Partir(string texto, int ancho)
    {
        var renglones = new List<string>();
        foreach (var parrafo in texto.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            var actual = new StringBuilder();
            foreach (var palabra in parrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var resto = palabra;
                while (resto.Length > ancho)
                {
                    if (actual.Length > 0)
                    {
                        renglones.Add(actual.ToString());
                        actual.Clear();
                    }

                    renglones.Add(resto[..ancho]);
                    resto = resto[ancho..];
                }

                if (actual.Length > 0 && actual.Length + 1 + resto.Length > ancho)
                {
                    renglones.Add(actual.ToString());
                    actual.Clear();
                }

                actual.Append(actual.Length > 0 ? " " : string.Empty).Append(resto);
            }

            renglones.Add(actual.ToString());
        }

        return renglones;
    }

    private sealed class Constructor(int ancho)
    {
        private readonly MemoryStream _bytes = new();

        public void Iniciar()
        {
            Comando(Esc, (byte)'@');      // Reinicia la impresora.
            Comando(Esc, (byte)'t', 2);   // Tabla de caracteres PC850 (acentos y ñ).
        }

        // D-90: pulso al cajón conectado a la impresora (conector 2, 50 ms encendido y 500 ms apagado).
        public void AbrirCajon() => Comando(Esc, (byte)'p', 0, 25, 250);

        public void Centrado(bool si) => Comando(Esc, (byte)'a', (byte)(si ? 1 : 0));

        public void Negritas(bool si) => Comando(Esc, (byte)'E', (byte)(si ? 1 : 0));

        // Doble ancho y doble alto: el texto ocupa el doble, así que se usa solo en una línea corta.
        public void Grande(bool si) => Comando(Gs, (byte)'!', (byte)(si ? 0x11 : 0x00));

        public void AltoDoble(bool si) => Comando(Gs, (byte)'!', (byte)(si ? 0x01 : 0x00));

        public void Linea(string texto)
        {
            var bytes = Pc850.GetBytes(texto);
            _bytes.Write(bytes);
            _bytes.WriteByte((byte)'\n');
        }

        public void Parrafo(string texto)
        {
            foreach (var renglon in Partir(texto, ancho))
            {
                Linea(renglon);
            }
        }

        public void Separador() => Linea(new string('-', ancho));

        /// <summary>Texto a la izquierda y monto a la derecha; si no caben, el monto baja de renglón.</summary>
        public void Columnas(string izquierda, string derecha)
        {
            if (izquierda.Length + 1 + derecha.Length <= ancho)
            {
                Linea(izquierda + new string(' ', ancho - izquierda.Length - derecha.Length) + derecha);
                return;
            }

            Parrafo(izquierda);
            Linea(derecha.PadLeft(ancho));
        }

        public void Cortar()
        {
            Comando(Esc, (byte)'d', 4);         // Avanza 4 renglones para que el corte no se coma el texto.
            Comando(Gs, (byte)'V', 66, 0);      // Corte parcial.
        }

        public byte[] Bytes() => _bytes.ToArray();

        private void Comando(params byte[] bytes) => _bytes.Write(bytes);
    }
}
