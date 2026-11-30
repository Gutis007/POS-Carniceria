using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PosPrincesa.App.Vistas;

/// <summary>
/// D-100: el lector de código de barras USB escribe como un teclado muy rápido y termina con Enter. Esta clase
/// reconoce esa ráfaga en la ventana principal, la manda a la pantalla abierta si es Ventas o Catálogo, quita del cuadro de texto lo que el lector escribió
/// y entrega el código. Una persona no teclea tan rápido, así que lo que escribe a mano no cambia.
/// PENDIENTE (Q-40): no se ha probado con el lector real; los tiempos son los comunes de estos lectores.
/// </summary>
public sealed class DetectorEscaner
{
    // Los lectores mandan cada carácter con unos pocos milisegundos de diferencia; una persona tarda más de 60.
    private const long MaximoEntreTeclasMs = 35;
    private const long MaximoAntesDeEnterMs = 100;
    // D-109: los códigos pueden ser muy cortos; con 2 caracteres ya se ve que llegaron a la velocidad del lector.
    // Un código de 1 carácter se escribe en el campo Código de barras y se confirma con Enter.
    private const int LargoMinimo = 2;

    private readonly Func<Action<string>?> _receptor;
    private readonly StringBuilder _rafaga = new();
    private readonly Stopwatch _reloj = Stopwatch.StartNew();
    private long _ultimaTeclaMs = long.MinValue / 2;
    private TextBox? _cuadro;
    private int _inicioEnCuadro;

    private DetectorEscaner(UIElement pantalla, Func<Action<string>?> receptor)
    {
        _receptor = receptor;
        pantalla.PreviewTextInput += AlEscribir;
        pantalla.PreviewKeyDown += AlPresionarTecla;
    }

    /// <param name="receptor">Quién recibe el código en este momento; null = no se intercepta (el Enter sigue normal).</param>
    public static void Conectar(UIElement pantalla, Func<Action<string>?> receptor) => _ = new DetectorEscaner(pantalla, receptor);

    private void AlEscribir(object sender, TextCompositionEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Text) || e.Text == "\r")
        {
            return;
        }

        var ahora = _reloj.ElapsedMilliseconds;
        if (_rafaga.Length == 0 || ahora - _ultimaTeclaMs > MaximoEntreTeclasMs)
        {
            // Empieza una ráfaga nueva: se recuerda dónde cae en el cuadro de texto para poder quitarla.
            _rafaga.Clear();
            _cuadro = Keyboard.FocusedElement as TextBox;
            _inicioEnCuadro = _cuadro is { } c ? c.SelectionStart : 0;
        }

        _rafaga.Append(e.Text);
        _ultimaTeclaMs = ahora;
    }

    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        var ahora = _reloj.ElapsedMilliseconds;
        var codigo = _rafaga.ToString();
        var esLector = codigo.Length >= LargoMinimo && ahora - _ultimaTeclaMs <= MaximoAntesDeEnterMs;
        _rafaga.Clear();
        if (!esLector || _receptor() is not { } alEscanear)
        {
            return;
        }

        QuitarDelCuadro(codigo);
        e.Handled = true;
        alEscanear(codigo);
    }

    private void QuitarDelCuadro(string codigo)
    {
        if (_cuadro is not { } cuadro)
        {
            return;
        }

        var texto = cuadro.Text;
        if (_inicioEnCuadro >= 0 && _inicioEnCuadro + codigo.Length <= texto.Length
            && string.CompareOrdinal(texto, _inicioEnCuadro, codigo, 0, codigo.Length) == 0)
        {
            cuadro.Text = texto.Remove(_inicioEnCuadro, codigo.Length);
            cuadro.CaretIndex = _inicioEnCuadro;
        }

        _cuadro = null;
    }
}
