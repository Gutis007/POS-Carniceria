using System.Windows.Controls;
using Microsoft.Win32;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class ReportesView : UserControl
{
    public ReportesView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is ReportesViewModel vm)
            {
                vm.PedirRuta = PedirRuta;
            }
        };
    }

    // Cuadro "Guardar como" de Windows; por omisión, en Documentos.
    private static string? PedirRuta(string nombre)
    {
        foreach (var invalido in System.IO.Path.GetInvalidFileNameChars())
        {
            nombre = nombre.Replace(invalido, '-');
        }

        var dialogo = new SaveFileDialog
        {
            Title = "Exportar reporte a Excel",
            FileName = nombre,
            DefaultExt = ".xlsx",
            Filter = "Libro de Excel (*.xlsx)|*.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            OverwritePrompt = true,
        };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }
}
