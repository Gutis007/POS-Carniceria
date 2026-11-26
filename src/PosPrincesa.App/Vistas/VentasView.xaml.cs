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
                anterior.EnfocarCantidad -= EnfocarCantidad;
            }

            if (e.NewValue is VentasViewModel nuevo)
            {
                nuevo.EnfocarProducto += EnfocarProducto;
                nuevo.EnfocarCantidad += EnfocarCantidad;
            }
        };
        Loaded += (_, _) => Foco.Enfocar(CampoProducto);
    }

    private VentasViewModel? Vm => DataContext as VentasViewModel;

    private bool EnTabla(object origen) =>
        ReferenceEquals(origen, Tabla) || (origen is ListBoxItem item && ItemsControl.ItemsControlFromItemContainer(item) == Tabla);

    private void EnfocarProducto(object? sender, EventArgs e) => Foco.Enfocar(CampoProducto);

    private void EnfocarCantidad(object? sender, EventArgs e) => Foco.Enfocar(CampoCantidad);

    // Teclado primero (CLAUDE.md, sección 9): una venta de 3 renglones se registra sin ratón.
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (Vm is not { } vm)
        {
            return;
        }

        var enProducto = ReferenceEquals(e.OriginalSource, CampoProducto);
        var enCantidad = ReferenceEquals(e.OriginalSource, CampoCantidad);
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

            case Key.Enter when enProducto:
                vm.ConfirmarProducto();
                e.Handled = true;
                break;

            case Key.Enter when enCantidad:
                if (vm.AgregarCommand.CanExecute(null))
                {
                    vm.AgregarCommand.Execute(null);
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
                Foco.Enfocar(CampoProducto);
                e.Handled = true;
                break;

            // Sin sugerencias, la flecha abajo pasa del campo Producto a la tabla de renglones.
            case Key.Down when enProducto && vm.Sugerencias.Count == 0 && vm.Renglones.Count > 0:
                Foco.Enfocar(Tabla);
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
