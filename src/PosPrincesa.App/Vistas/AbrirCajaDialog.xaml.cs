using System.Windows.Controls;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class AbrirCajaDialog : UserControl
{
    public AbrirCajaDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => CampoFondo.Focus();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is AbrirCajaDialogViewModel anterior)
            {
                anterior.EnfocarMonto -= Enfocar;
            }

            if (e.NewValue is AbrirCajaDialogViewModel nuevo)
            {
                nuevo.EnfocarMonto += Enfocar;
            }
        };
    }

    private void Enfocar(object? sender, EventArgs e) => CampoFondo.Focus();
}
