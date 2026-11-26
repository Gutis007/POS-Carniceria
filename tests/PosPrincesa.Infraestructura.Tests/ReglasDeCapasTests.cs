using System.Reflection;

namespace PosPrincesa.Infraestructura.Tests;

// Verifica las reglas de capas de CLAUDE.md, sección 4.
public class ReglasDeCapasTests
{
    private static readonly string[] Prohibidos = ["PresentationFramework", "PresentationCore", "WindowsBase", "PosPrincesa.App"];

    [Fact]
    public void PosPrincesa_Infraestructura_NoReferenciaCapasNiBibliotecasProhibidas()
    {
        var referencias = Assembly.Load("PosPrincesa.Infraestructura")
            .GetReferencedAssemblies()
            .Select(r => r.Name ?? string.Empty);

        var violaciones = referencias
            .Where(r => Prohibidos.Any(p => r.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(violaciones);
    }
}
