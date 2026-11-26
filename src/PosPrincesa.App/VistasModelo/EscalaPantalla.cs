using System.Windows;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.App.VistasModelo;

/// <summary>
/// D-96: el tamaño de la interfaz es el recurso "EscalaInterfaz" (factor de PrincipalView). Se asigna al
/// arrancar, al cambiarlo en Ajustes y después de restaurar un respaldo.
/// </summary>
public static class EscalaPantalla
{
    /// <summary>D-108: tamaños que caben en el monitor principal; la ventana cubre toda la pantalla.</summary>
    public static IReadOnlyList<int> OpcionesQueCaben() =>
        EscalaInterfaz.QueCaben(SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);

    public static int ParaEstaPantalla(int guardado) =>
        EscalaInterfaz.ParaPantalla(guardado, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);

    public const string Recurso = "EscalaInterfaz";

    public static void Aplicar(int porcentaje)
    {
        if (Application.Current?.Resources is not { } recursos)
        {
            return;
        }

        // D-108: si lo guardado no cabe en este monitor, se usa el más grande que cabe (sin barras de desplazamiento).
        recursos[Recurso] = ParaEstaPantalla(porcentaje) / 100d;
    }
}
