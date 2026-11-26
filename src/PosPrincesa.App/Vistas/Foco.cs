using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace PosPrincesa.App.Vistas;

/// <summary>
/// <c>vistas:Foco.Inicial="True"</c> pone el foco del teclado en el control al mostrarse. Las ventanas
/// (*Dialog) lo usan para que Enter y Esc lleguen a ellas y no a la pantalla de abajo (teclado primero).
/// </summary>
public static class Foco
{
    public static readonly DependencyProperty InicialProperty = DependencyProperty.RegisterAttached(
        "Inicial", typeof(bool), typeof(Foco), new PropertyMetadata(false, AlCambiarInicial));

    public static bool GetInicial(DependencyObject elemento) => (bool)elemento.GetValue(InicialProperty);

    public static void SetInicial(DependencyObject elemento, bool valor) => elemento.SetValue(InicialProperty, valor);

    private static void AlCambiarInicial(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement elemento && e.NewValue is true)
        {
            elemento.Loaded += (_, _) => Enfocar(elemento);
        }
    }

    /// <summary>
    /// Pone el foco ya, si el control está en pantalla, para que la siguiente tecla llegue a él (una
    /// flecha seguida de Enter, por ejemplo). Si todavía no se dibuja, espera a que se dibuje.
    /// </summary>
    public static void Enfocar(FrameworkElement elemento)
    {
        if (elemento.IsLoaded && elemento.IsVisible)
        {
            Aplicar(elemento);
            return;
        }

        elemento.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Aplicar(elemento));
    }

    private static void Aplicar(FrameworkElement elemento)
    {
        // En una lista, el foco va a la opción marcada para que la primera flecha ya se mueva.
        if (elemento is ListBox { SelectedIndex: >= 0 } lista &&
            lista.ItemContainerGenerator.ContainerFromIndex(lista.SelectedIndex) is ListBoxItem opcion)
        {
            opcion.Focus();
            return;
        }

        elemento.Focus();
        Keyboard.Focus(elemento);
        if (elemento is TextBox campo)
        {
            campo.SelectAll();
        }
    }
}
