using System.Windows.Controls;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class BuscarProductoDialog : UserControl
{
    public BuscarProductoDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => Foco.Enfocar(CampoTexto);
        PreviewKeyDown += AlPresionarTecla;
    }

    // Teclado primero (RNF-11): el foco se queda en el buscador; las flechas mueven la selección de la lista.
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (DataContext is not BuscarProductoDialogViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                vm.Mover(1);
                break;
            case Key.Up:
                vm.Mover(-1);
                break;
            case Key.PageDown:
                vm.Mover(8);
                break;
            case Key.PageUp:
                vm.Mover(-8);
                break;
            case Key.Enter:
                vm.AceptarCommand.Execute(null);
                break;
            case Key.Escape:
                vm.CancelarCommand.Execute(null);
                break;
            default:
                return;
        }

        if (vm.Seleccionada is { } fila)
        {
            Lista.ScrollIntoView(fila);
        }

        e.Handled = true;
    }
}
