using CommunityToolkit.Mvvm.ComponentModel;

namespace PosPrincesa.App.Navegacion;

/// <summary>
/// ViewModel de una ventana modal (*Dialog). Se muestra sobre la pantalla con el fondo oscurecido
/// (CLAUDE.md, sección 9) y termina al llamar a <see cref="Cerrar"/>.
/// </summary>
public abstract class DialogoViewModel<TResultado> : ObservableObject
{
    private readonly TaskCompletionSource<TResultado?> _resultado = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<TResultado?> Resultado => _resultado.Task;

    protected void Cerrar(TResultado? resultado) => _resultado.TrySetResult(resultado);
}

public interface IDialogoService
{
    Task<TResultado?> MostrarAsync<TResultado>(DialogoViewModel<TResultado> dialogo);
}

public sealed partial class DialogoService : ObservableObject, IDialogoService
{
    private readonly Stack<object> _anteriores = new();

    /// <summary>ViewModel del diálogo visible; null si no hay ninguno.</summary>
    [ObservableProperty]
    private object? _actual;

    public async Task<TResultado?> MostrarAsync<TResultado>(DialogoViewModel<TResultado> dialogo)
    {
        if (Actual is not null)
        {
            _anteriores.Push(Actual);
        }

        Actual = dialogo;
        if (dialogo is ICargable cargable)
        {
            _ = cargable.CargarAsync();
        }

        try
        {
            return await dialogo.Resultado;
        }
        finally
        {
            Actual = _anteriores.Count > 0 ? _anteriores.Pop() : null;
        }
    }
}
