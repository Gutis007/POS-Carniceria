using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;

namespace PosPrincesa.App.VistasModelo;

/// <summary>RF-68, RNF-27, D-103: ventana "¿Qué datos guarda este programa?". El texto viene de RespaldoService.</summary>
public sealed partial class DatosGuardadosDialogViewModel(IReadOnlyList<ApartadoAyudaDto> apartados) : DialogoViewModel<bool>
{
    public IReadOnlyList<ApartadoAyudaDto> Apartados { get; } = apartados;

    [RelayCommand]
    private void Cerrar() => Cerrar(true);
}
