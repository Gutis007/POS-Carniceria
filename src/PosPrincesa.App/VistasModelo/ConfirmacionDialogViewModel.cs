using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;

namespace PosPrincesa.App.VistasModelo;

/// <summary>Pregunta de sí o no con fondo oscurecido. Devuelve true si se eligió la acción.</summary>
public sealed partial class ConfirmacionDialogViewModel(string titulo, string texto, string textoAccion) : DialogoViewModel<bool>
{
    public string Titulo { get; } = titulo;

    public string Texto { get; } = texto;

    public string TextoAccion { get; } = textoAccion;

    [RelayCommand]
    private void Aceptar() => Cerrar(true);

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}
