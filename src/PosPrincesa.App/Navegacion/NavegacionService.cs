using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Navegacion;

/// <summary>
/// Cambia la sección visible. Cada sección registra su ViewModel en el contenedor como
/// servicio con clave: <c>AddKeyedTransient&lt;object, CorteViewModel&gt;(Seccion.Corte)</c>.
/// El tiempo de vida del registro decide si la sección conserva su estado al volver a ella.
/// Mientras una sección no tenga ViewModel propio se muestra <see cref="SeccionPendienteViewModel"/>.
/// </summary>
public partial class NavegacionService(IServiceProvider servicios) : ObservableObject, INavegacionService
{
    [ObservableProperty]
    private Seccion? _seccionActual;

    [ObservableProperty]
    private object? _vistaModeloActual;

    public void IrA(Seccion seccion)
    {
        var vistaModelo = servicios.GetKeyedService<object>(seccion) ?? new SeccionPendienteViewModel(seccion);
        SeccionActual = seccion;
        Presentar(vistaModelo);
    }

    public void Mostrar(object vistaModelo)
    {
        SeccionActual = null;
        Presentar(vistaModelo);
    }

    private void Presentar(object vistaModelo)
    {
        VistaModeloActual = vistaModelo;
        if (vistaModelo is ICargable cargable)
        {
            _ = cargable.CargarAsync();
        }
    }
}
