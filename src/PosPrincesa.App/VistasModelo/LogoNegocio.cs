using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace PosPrincesa.App.VistasModelo;

/// <summary>
/// RF-66: el logo de fondo de todas las pantallas es el recurso "LogoNegocio" (PrincipalView). Se asigna al
/// arrancar, al cargar uno nuevo en Ajustes y después de restaurar un respaldo.
/// </summary>
public static class LogoNegocio
{
    public const string Recurso = "LogoNegocio";

    public static void Aplicar(byte[]? imagen)
    {
        var recursos = Application.Current?.Resources;
        if (recursos is null)
        {
            return;
        }

        if (imagen is not { Length: > 0 })
        {
            recursos.Remove(Recurso);
            return;
        }

        try
        {
            var mapa = new BitmapImage();
            using (var flujo = new MemoryStream(imagen))
            {
                mapa.BeginInit();
                mapa.CacheOption = BitmapCacheOption.OnLoad;
                mapa.StreamSource = flujo;
                mapa.EndInit();
            }

            mapa.Freeze();
            recursos[Recurso] = mapa;
        }
        catch (Exception error) when (error is NotSupportedException or FileFormatException or InvalidOperationException)
        {
            // Una imagen que WPF no puede leer no debe impedir trabajar: simplemente no hay logo de fondo.
            recursos.Remove(Recurso);
        }
    }
}
