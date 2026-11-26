using CommunityToolkit.Mvvm.ComponentModel;

namespace PosPrincesa.App.VistasModelo;

/// <summary>Opción que se elige con un botón (estilo BotonOpcion o BotonChip): categoría, unidad, modo, etc.</summary>
public sealed partial class OpcionViewModel(string texto, object? valor) : ObservableObject
{
    public string Texto { get; } = texto;

    public object? Valor { get; } = valor;

    [ObservableProperty]
    private bool _seleccionado;

    public static void Elegir(IEnumerable<OpcionViewModel> opciones, OpcionViewModel elegida)
    {
        foreach (var opcion in opciones)
        {
            opcion.Seleccionado = opcion == elegida;
        }
    }
}
