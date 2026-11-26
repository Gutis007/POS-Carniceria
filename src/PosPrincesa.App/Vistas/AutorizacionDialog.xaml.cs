using System.Windows;
using System.Windows.Controls;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class AutorizacionDialog : UserControl
{
    public AutorizacionDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => Foco.Enfocar(CampoPin);
    }

    // El PIN no se enlaza (PasswordBox no lo permite a propósito); se pasa al ViewModel al escribirlo.
    private void AlCambiarPin(object sender, RoutedEventArgs e)
    {
        if (DataContext is AutorizacionDialogViewModel vm)
        {
            vm.Pin = CampoPin.Password;
        }
    }
}
