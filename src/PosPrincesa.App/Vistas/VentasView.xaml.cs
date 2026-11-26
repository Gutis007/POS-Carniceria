using System.Windows.Controls;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class VentasView : UserControl
{
    public VentasView()
    {
        InitializeComponent();
        PreviewKeyDown += AlPresionarTecla;
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is VentasViewModel anterior)
            {
                anterior.EnfocarProducto -= EnfocarProducto;
            }

            if (e.NewValue is VentasViewModel nuevo)
            {
                nuevo.EnfocarProducto += EnfocarProducto;
            }
        };
        Loaded += (_, _) => Foco.Enfocar(CampoCodigo);
    }

    private VentasViewModel? Vm => DataContext as VentasViewModel;

    private bool EnTabla(object origen) =>
        ReferenceEquals(origen, Tabla) || (origen is ListBoxItem item && ItemsControl.ItemsControlFromItemContainer(item) == Tabla);

    private void EnfocarProducto(object? sender, EventArgs e) => Foco.Enfocar(CampoCodigo);

    // Teclado primero (CLAUDE.md, sección 9): una venta de 3 renglones se registra sin ratón.
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (Vm is not { } vm)
        {
            return;
        }

        var enCodigo = ReferenceEquals(e.OriginalSource, CampoCodigo);
        ICommand? comando = e.Key switch
        {
            Key.F1 => vm.NuevaVentaCommand,
            Key.F2 => vm.CambiarClienteCommand,
            Key.F3 => vm.BuscarProductoCommand,
            Key.F5 => vm.DescuentoCommand,
            Key.F9 => vm.TicketsCommand,
            Key.F12 => vm.CobrarCommand,
            _ => null,
        };

        if (comando is not null)
        {
            if (comando.CanExecute(null))
            {
                comando.Execute(null);
            }

            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            // D-101: + y − sobre la tabla cambian las piezas del renglón elegido.
            case Key.Add or Key.OemPlus when EnTabla(e.OriginalSource):
                vm.MasPiezaCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.Subtract or Key.OemMinus when EnTabla(e.OriginalSource):
                vm.MenosPiezaCommand.Execute(null);
                e.Handled = true;
                break;

            // D-110: Enter en "Código de barras" busca el código; vacío abre la búsqueda.
            case Key.Enter when enCodigo:
                if (vm.ConfirmarCodigoCommand.CanExecute(null))
                {
                    vm.ConfirmarCodigoCommand.Execute(null);
                }

                e.Handled = true;
                break;

            // En la tabla, Enter corrige el renglón marcado (RF-20, RF-23).
            case Key.Enter when EnTabla(e.OriginalSource):
                if (vm.CorregirRenglonCommand.CanExecute(null))
                {
                    vm.CorregirRenglonCommand.Execute(null);
                }

                e.Handled = true;
                break;

            case Key.Enter:
                Foco.Enfocar(CampoCodigo);
                e.Handled = true;
                break;

            // La flecha abajo pasa del código a la tabla de renglones.
            case Key.Down when enCodigo && vm.Renglones.Count > 0:
                Foco.Enfocar(Tabla);
                e.Handled = true;
                break;

            // En un campo con texto, Supr borra texto; fuera de ahí quita el renglón elegido.
            case Key.Delete when e.OriginalSource is not TextBox { Text.Length: > 0 }:
                if (vm.QuitarRenglonCommand.CanExecute(null))
                {
                    vm.QuitarRenglonCommand.Execute(null);
                }

                e.Handled = true;
                break;

            case Key.Escape:
                vm.Escape();
                e.Handled = true;
                break;
        }
    }
}
