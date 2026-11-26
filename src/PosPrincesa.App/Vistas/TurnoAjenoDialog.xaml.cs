using System.Windows.Controls;

namespace PosPrincesa.App.Vistas;

public partial class TurnoAjenoDialog : UserControl
{
    public TurnoAjenoDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => BotonCorte.Focus();
    }
}
