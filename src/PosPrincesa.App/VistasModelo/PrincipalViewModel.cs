using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;

namespace PosPrincesa.App.VistasModelo;

public partial class PrincipalViewModel : ObservableObject
{
    public PrincipalViewModel(INavegacionService navegacion, FlujoSesion flujo, DialogoService dialogos)
    {
        Navegacion = navegacion;
        Flujo = flujo;
        Dialogos = dialogos;
        Opciones = Enum.GetValues<Seccion>().Select(s => new OpcionMenuViewModel(s)).ToList();

        navegacion.PropertyChanged += AlCambiarNavegacion;
    }

    public INavegacionService Navegacion { get; }

    public FlujoSesion Flujo { get; }

    public DialogoService Dialogos { get; }

    // El orden del menú es fijo (CLAUDE.md, sección 9).
    public IReadOnlyList<OpcionMenuViewModel> Opciones { get; }

    public string Titulo => "Carnicería Princesa";

    [RelayCommand]
    private void IrA(Seccion seccion) => Navegacion.IrA(seccion);

    /// <summary>
    /// D-100: la pantalla que recibe lo que manda el lector, o null. Con una ventana abierta encima no se
    /// intercepta: el código cae en el cuadro de texto de esa ventana (por ejemplo "Código de barras").
    /// </summary>
    public IRecibeEscaneo? ReceptorEscaneo => Dialogos.Actual is null ? Navegacion.VistaModeloActual as IRecibeEscaneo : null;

    private void AlCambiarNavegacion(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(INavegacionService.SeccionActual))
        {
            return;
        }

        foreach (var opcion in Opciones)
        {
            opcion.EsActiva = opcion.Seccion == Navegacion.SeccionActual;
        }
    }
}
