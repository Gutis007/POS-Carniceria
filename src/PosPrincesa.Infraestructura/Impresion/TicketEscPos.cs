using System.Text;
using PosPrincesa.Aplicacion.Impresion;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Impresion;

/// <summary>
/// Arma los bytes ESC/POS de un ticket (D-71, D-84) sin bibliotecas. Fuente A: 32 columnas en papel de
/// 58 mm y 48 en papel de 80 mm. Los acentos y la ñ van en la tabla de caracteres PC850.
/// </summary>
public static class TicketEscPos
{
    private const byte Esc = 0x1B;
    private const byte Gs = 0x1D;

    static TicketEscPos() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static Encoding Pc850 => Encoding.GetEncoding(850);

    public static int Columnas(int anchoPapelMm) => ArmadorTicket.Columnas(anchoPapelMm);

    /// <summary>D-115: el acomodo lo decide <see cref="ArmadorTicket"/>; aquí solo se traduce a comandos.</summary>
    public static byte[] Ticket(Ticket t, int anchoPapelMm, DisenoTicket? diseno = null)
    {
        var b = new Constructor(Columnas(anchoPapelMm));
        b.Iniciar();
        if (t.AbrirCajon)
        {
            b.AbrirCajon();
        }

        // Los comandos de formato solo se mandan cuando cambian, como en el ticket de D-84.
        var (centrado, tamano, negritas) = (false, TamanoRenglon.Normal, false);
        foreach (var r in ArmadorTicket.Armar(t, diseno ?? DisenoTicket.Predeterminado, Columnas(anchoPapelMm)))
        {
            if (r.Centrado != centrado)
            {
                b.Centrado(centrado = r.Centrado);
            }

            if (r.Tamano != tamano)
            {
                b.Tamano(tamano = r.Tamano);
            }

            if (r.Negritas != negritas)
            {
                b.Negritas(negritas = r.Negritas);
            }

            b.Linea(r.Texto);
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
    public static IReadOnlyList<string> Partir(string texto, int ancho) => ArmadorTicket.Partir(texto, ancho);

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

        // Grande = doble ancho y doble alto (caben la mitad de las columnas); AltoDoble conserva el ancho.
        public void Tamano(TamanoRenglon tamano) => Comando(Gs, (byte)'!', tamano switch
        {
            TamanoRenglon.Grande => 0x11,
            TamanoRenglon.AltoDoble => 0x01,
            _ => 0x00,
        });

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

        public void Cortar()
        {
            Comando(Esc, (byte)'d', 4);         // Avanza 4 renglones para que el corte no se coma el texto.
            Comando(Gs, (byte)'V', 66, 0);      // Corte parcial.
        }

        public byte[] Bytes() => _bytes.ToArray();

        private void Comando(params byte[] bytes) => _bytes.Write(bytes);
    }
}
