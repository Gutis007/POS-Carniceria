using System.Windows.Controls;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class InicioView : UserControl
{
    public InicioView()
    {
        InitializeComponent();
        PreviewKeyDown += AlPresionarTecla;
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is InicioViewModel anterior)
            {
                anterior.EnfocarBuscador -= Enfocar;
            }

            if (e.NewValue is InicioViewModel nuevo)
            {
                nuevo.EnfocarBuscador += Enfocar;
            }
        };
        Loaded += (_, _) => Foco.Enfocar(CampoBuscar);
    }

    private void Enfocar(object? sender, EventArgs e) => Foco.Enfocar(CampoBuscar);

    // F4 Buscar (CLAUDE.md, sección 9); Esc limpia la búsqueda.
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (DataContext is not InicioViewModel vm)
        {
            return;
        }

        if (e.Key == Key.F4)
        {
            vm.BuscarCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && ReferenceEquals(e.OriginalSource, CampoBuscar))
        {
            vm.LimpiarCommand.Execute(null);
            e.Handled = true;
        }
    }
}
