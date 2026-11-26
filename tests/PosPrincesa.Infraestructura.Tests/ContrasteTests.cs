using System.Globalization;
using System.Xml.Linq;

namespace PosPrincesa.Infraestructura.Tests;

/// <summary>
/// RNF-09: contraste de al menos 4.5:1 en texto normal y 3:1 en elementos gráficos, con la fórmula de WCAG 2.x.
/// Lee los colores de Recursos/Tokens.xaml para que un cambio de color que baje el contraste se note aquí.
/// No cubre el texto encima del logo de fondo: depende de la imagen que cargue cada negocio.
/// </summary>
public class ContrasteTests
{
    private const double TextoNormal = 4.5;
    private const double ElementoGrafico = 3.0;

    private static readonly Lazy<Dictionary<string, string>> Colores = new(LeerTokens);

    // Combinaciones de texto y fondo que usan las pantallas (nombres de rol de Tokens.xaml).
    public static TheoryData<string, string> TextoSobreFondo() => new()
    {
        { "TextoPrincipal", "SuperficieSolida" },
        { "TextoPrincipal", "FondoApp" },
        { "TextoPrincipal", "Superficie" },
        { "TextoPrincipal", "FilaAlterna" },
        { "TextoPrincipal", "Resalte" },
        { "TextoPrincipal", "FondoChip" },
        { "TextoPrincipal", "AlertaFondo" },
        { "TextoSecundario", "SuperficieSolida" },
        { "TextoSecundario", "FondoApp" },
        { "TextoSecundario", "Superficie" },
        { "TextoSecundario", "FilaAlterna" },
        { "TextoSobreMenu", "Menu" },
        { "TextoSobreMenu", "MenuActivo" },
        { "TextoSobreMenu", "FondoEncabezado" },
        { "TextoSobreMenu", "AccionPrincipal" },
        { "AccionPrincipal", "SuperficieSolida" },
        { "AccionPrincipal", "FilaAlterna" },
        { "AccionPrincipal", "FondoApp" },
        { "Alerta", "AlertaFondo" },
        { "MenuActivo", "FondoApp" },
        { "MenuActivo", "Resalte" },
        { "TextoDestacadoSobreRojo", "Menu" },
        { "TextoDestacadoSobreRojo", "FondoEncabezado" },
        { "TextoSugerencia", "SuperficieSolida" },
    };

    [Theory]
    [MemberData(nameof(TextoSobreFondo))]
    public void RNF09_TextoSobreFondo_AlMenos45(string texto, string fondo)
    {
        var razon = Razon(Color(texto), Color(fondo));
        Assert.True(razon >= TextoNormal, $"{texto} sobre {fondo}: {razon:0.00}:1, menos de {TextoNormal}:1.");
    }

    [Theory]
    [InlineData("BordeCampo", "SuperficieSolida")]
    [InlineData("GraficaIngreso", "SuperficieSolida")]
    [InlineData("GraficaEgreso", "SuperficieSolida")]
    public void RNF09_ElementoGrafico_AlMenos3(string elemento, string fondo)
    {
        var razon = Razon(Color(elemento), Color(fondo));
        Assert.True(razon >= ElementoGrafico, $"{elemento} sobre {fondo}: {razon:0.00}:1, menos de {ElementoGrafico}:1.");
    }

    // Por eso el amarillo lleva siempre texto negro (CLAUDE.md, sección 9): el gris secundario no alcanza.
    [Fact]
    public void RNF09_TextoSecundarioSobreAmarillo_NoAlcanza()
    {
        Assert.True(Razon(Color("TextoSecundario"), Color("Resalte")) < TextoNormal);
    }

    private static (double R, double G, double B) Color(string rol)
    {
        var argb = Colores.Value[rol];
        var (a, r, g, b) = Partes(argb);
        if (a == 255)
        {
            return (r, g, b);
        }

        // Un color con transparencia (Superficie, blanco al 78 %) se mezcla con el fondo de la aplicación.
        var (_, fr, fg, fb) = Partes(Colores.Value["FondoApp"]);
        var alfa = a / 255.0;
        return ((r * alfa) + (fr * (1 - alfa)), (g * alfa) + (fg * (1 - alfa)), (b * alfa) + (fb * (1 - alfa)));
    }

    private static (int A, int R, int G, int B) Partes(string argb)
    {
        int Byte(int i) => int.Parse(argb.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (Byte(0), Byte(2), Byte(4), Byte(6));
    }

    // Razón de contraste de WCAG 2.x: (L1 + 0.05) / (L2 + 0.05), con L la luminancia relativa.
    private static double Razon((double R, double G, double B) uno, (double R, double G, double B) otro)
    {
        var (l1, l2) = (Luminancia(uno), Luminancia(otro));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double Luminancia((double R, double G, double B) c)
    {
        static double Canal(double v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Canal(c.R)) + (0.7152 * Canal(c.G)) + (0.0722 * Canal(c.B));
    }

    /// <summary>Colores de Tokens.xaml como AARRGGBB, tanto de la paleta como de los brushes de rol.</summary>
    private static Dictionary<string, string> LeerTokens()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "PosPrincesa.sln")))
        {
            carpeta = carpeta.Parent;
        }

        Assert.NotNull(carpeta);
        var xaml = XDocument.Load(Path.Combine(carpeta.FullName, "src", "PosPrincesa.App", "Recursos", "Tokens.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var paleta = new Dictionary<string, string>(StringComparer.Ordinal) { ["White"] = "FFFFFFFF" };
        foreach (var color in xaml.Root!.Elements().Where(e => e.Name.LocalName == "Color"))
        {
            paleta[(string)color.Attribute(x + "Key")!] = Normalizar(color.Value.Trim());
        }

        var colores = new Dictionary<string, string>(paleta, StringComparer.Ordinal);
        foreach (var brush in xaml.Root.Elements().Where(e => e.Name.LocalName == "SolidColorBrush"))
        {
            var valor = (string)brush.Attribute("Color")!;
            colores[(string)brush.Attribute(x + "Key")!] = valor.StartsWith('{')
                ? paleta[valor.Replace("{StaticResource", string.Empty, StringComparison.Ordinal).Trim(' ', '}')]
                : paleta.TryGetValue(valor, out var nombrado) ? nombrado : Normalizar(valor);
        }

        return colores;
    }

    private static string Normalizar(string hex)
    {
        var limpio = hex.TrimStart('#');
        return limpio.Length == 6 ? "FF" + limpio : limpio;
    }
}
