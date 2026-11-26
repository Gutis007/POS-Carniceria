using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class AccesoView : UserControl
{
    public AccesoView()
    {
        InitializeComponent();
        // D-95: con varios usuarios el foco empieza en la lista; los números van al PIN desde cualquier lado.
        Loaded += (_, _) =>
        {
            if (DataContext is AccesoViewModel { Seleccionado: null })
            {
                ListaUsuarios.Focus();
            }
            else
            {
                Focus();
            }
        };
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is AccesoViewModel vm)
            {
                vm.PropertyChanged += (_, c) =>
                {
                    if (c.PropertyName == nameof(AccesoViewModel.CreandoPin) && vm.CreandoPin)
                    {
                        Dispatcher.BeginInvoke(() => CampoNombre.Focus(), System.Windows.Threading.DispatcherPriority.Input);
                    }
                };
            }
        };
        PreviewKeyDown += AlPresionarTecla;
    }

    // Teclado primero (CLAUDE.md, sección 9): el PIN se escribe sin ratón.
    // D-98: sin sesión no hay venta en captura que perder; se cierra la ventana principal sin preguntar.
    private void AlCerrarPuntoDeVenta(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();

    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (DataContext is not AccesoViewModel vm)
        {
            return;
        }

        // Con la lista de usuarios abierta, las flechas y Enter son de la lista: Enter elige al usuario.
        if (ListaUsuarios.IsDropDownOpen)
        {
            return;
        }

        // En el campo del nombre (D-44) las teclas escriben texto; Enter pasa al PIN.
        if (e.OriginalSource is TextBox)
        {
            if (e.Key == Key.Enter)
            {
                Focus();
                e.Handled = true;
            }

            return;
        }

        var digito = e.Key switch
        {
            >= Key.D0 and <= Key.D9 => (char)('0' + (e.Key - Key.D0)),
            >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (e.Key - Key.NumPad0)),
            _ => (char?)null,
        };

        if (digito is { } d)
        {
            vm.DigitoCommand.Execute(d.ToString());
            e.Handled = true;
        }
        else if (e.Key == Key.Back)
        {
            vm.BorrarCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && vm.EntrarCommand.CanExecute(null))
        {
            vm.EntrarCommand.Execute(null);
            e.Handled = true;
        }
    }
}
