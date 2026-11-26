using System.Windows.Controls;
using Microsoft.Win32;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class BitacoraView : UserControl
{
    public BitacoraView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is BitacoraViewModel vm)
            {
                vm.PedirRuta = PedirRuta;
            }
        };
    }

    private static string? PedirRuta(string nombre)
    {
        var dialogo = new SaveFileDialog
        {
            Title = "Exportar bitácora a Excel",
            FileName = nombre,
            DefaultExt = ".xlsx",
            Filter = "Libro de Excel (*.xlsx)|*.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            OverwritePrompt = true,
        };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }
}
