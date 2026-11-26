using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace PosPrincesa.App.Vistas;

/// <summary>
/// PasswordBox no deja enlazar su texto, a propósito. En las ventanas hechas con plantillas (sin código
/// detrás) esta propiedad adjunta pasa el PIN al ViewModel al escribirlo; nunca lo escribe de vuelta.
/// Uso: <c>&lt;PasswordBox v:PinEnlazado.Valor="{Binding Pin, Mode=OneWayToSource}" /&gt;</c>.
/// </summary>
public static class PinEnlazado
{
    public static readonly DependencyProperty ValorProperty =
        DependencyProperty.RegisterAttached("Valor", typeof(string), typeof(PinEnlazado), new PropertyMetadata(string.Empty));

    static PinEnlazado() =>
        EventManager.RegisterClassHandler(typeof(PasswordBox), PasswordBox.PasswordChangedEvent, new RoutedEventHandler(AlCambiarPin));

    public static string GetValor(DependencyObject elemento) => (string)elemento.GetValue(ValorProperty);

    public static void SetValor(DependencyObject elemento, string valor) => elemento.SetValue(ValorProperty, valor);

    private static void AlCambiarPin(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox caja && BindingOperations.IsDataBound(caja, ValorProperty))
        {
            SetValor(caja, caja.Password);
        }
    }
}
