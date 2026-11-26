using System.Reflection;

namespace PosPrincesa.Dominio.Tests;

// Verifica las reglas de capas de CLAUDE.md, sección 4.
public class ReglasDeCapasTests
{
    private static readonly string[] Prohibidos = ["Microsoft.EntityFrameworkCore", "PresentationFramework", "PresentationCore", "WindowsBase", "PosPrincesa.Aplicacion", "PosPrincesa.Infraestructura", "PosPrincesa.App"];

    [Fact]
    public void PosPrincesa_Dominio_NoReferenciaCapasNiBibliotecasProhibidas()
    {
        var referencias = Assembly.Load("PosPrincesa.Dominio")
            .GetReferencedAssemblies()
            .Select(r => r.Name ?? string.Empty);

        var violaciones = referencias
            .Where(r => Prohibidos.Any(p => r.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(violaciones);
    }
}
