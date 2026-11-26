using System.Windows.Controls;

namespace PosPrincesa.App.Vistas;

public partial class CorteView : UserControl
{
    public CorteView()
    {
        InitializeComponent();
        Loaded += (_, _) => CampoContado.Focus();
    }
}
