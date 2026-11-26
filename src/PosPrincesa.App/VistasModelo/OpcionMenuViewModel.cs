using CommunityToolkit.Mvvm.ComponentModel;
using PosPrincesa.App.Navegacion;

namespace PosPrincesa.App.VistasModelo;

public partial class OpcionMenuViewModel(Seccion seccion) : ObservableObject
{
    public Seccion Seccion { get; } = seccion;

    public string Texto { get; } = seccion.Texto();

    [ObservableProperty]
    private bool _esActiva;
}
