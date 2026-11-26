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
            }

            if (e.NewValue is PedidoEditorViewModel nuevo)
            {
                nuevo.EnfocarProducto += EnfocarProducto;
            }
        };
    }

    private void EnfocarProducto(object? sender, EventArgs e) => Foco.Enfocar(CampoCodigo);

    // Teclado primero: F2 cliente, F3 buscar producto, Enter en "Código de barras" busca el código (vacío: la búsqueda).
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (DataContext is not PedidoEditorViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F2:
                vm.CambiarClienteCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.F3:
                vm.BuscarProductoCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Enter when ReferenceEquals(e.OriginalSource, CampoCodigo):
                vm.ConfirmarCodigoCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }
}
