using System.Windows.Controls;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class PedidoEditorView : UserControl
{
    public PedidoEditorView()
    {
        InitializeComponent();
        PreviewKeyDown += AlPresionarTecla;
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is PedidoEditorViewModel anterior)
            {
                anterior.EnfocarProducto -= EnfocarProducto;
                anterior.EnfocarCantidad -= EnfocarCantidad;
            }

            if (e.NewValue is PedidoEditorViewModel nuevo)
            {
                nuevo.EnfocarProducto += EnfocarProducto;
                nuevo.EnfocarCantidad += EnfocarCantidad;
            }
        };
    }

    private void EnfocarProducto(object? sender, EventArgs e) => Foco.Enfocar(CampoProducto);

    private void EnfocarCantidad(object? sender, EventArgs e) => Foco.Enfocar(CampoCantidad);

    // Teclado primero: F2 cliente, Enter en Producto elige la sugerencia, Enter en Cantidad agrega.
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (DataContext is not PedidoEditorViewModel vm)
        {
            return;
        }

        var enProducto = ReferenceEquals(e.OriginalSource, CampoProducto);
        switch (e.Key)
        {
            case Key.F2:
                vm.CambiarClienteCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Enter when enProducto:
                vm.ConfirmarProducto();
                e.Handled = true;
                break;
            case Key.Enter when ReferenceEquals(e.OriginalSource, CampoCantidad):
                vm.AgregarCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Down when enProducto && vm.Sugerencias.Count > 0:
                vm.MoverSugerencia(1);
                e.Handled = true;
                break;
            case Key.Up when enProducto && vm.Sugerencias.Count > 0:
                vm.MoverSugerencia(-1);
                e.Handled = true;
                break;
        }
    }
}
