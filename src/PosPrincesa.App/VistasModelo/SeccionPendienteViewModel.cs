using PosPrincesa.App.Navegacion;

namespace PosPrincesa.App.VistasModelo;

// Marcador para las secciones que aún no se construyen (CLAUDE.md, sección 13).
public sealed class SeccionPendienteViewModel(Seccion seccion)
{
    public string Titulo { get; } = seccion.Texto();

    public string Mensaje { get; } = "Esta sección todavía está en construcción.";
}
