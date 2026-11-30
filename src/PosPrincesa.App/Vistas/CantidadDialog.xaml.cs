using System.Windows.Controls;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class CantidadDialog : UserControl
{
    public CantidadDialog()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Foco.Enfocar(CampoCantidad);
            CampoCantidad.SelectAll();
        };
        PreviewKeyDown += AlPresionarTecla;
    }

    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (DataContext is not CantidadDialogViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                vm.AceptarCommand.Execute(null);
                break;
            case Key.Escape:
                vm.CancelarCommand.Execute(null);
                break;
            case Key.F2:
                vm.PesarDeNuevoCommand.Execute(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
