using System.Windows.Controls;
using Microsoft.Win32;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class EstadoCuentaView : UserControl
{
    public EstadoCuentaView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is EstadoCuentaViewModel vm)
            {
                vm.PedirRuta = PedirRuta;
            }
        };
    }

    // Cuadro "Guardar como" de Windows; por omisión, en Documentos.
    private static string? PedirRuta(string nombre)
    {
        var dialogo = new SaveFileDialog
        {
            Title = "Guardar estado de cuenta",
            FileName = nombre,
            DefaultExt = ".pdf",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            OverwritePrompt = true,
        };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }
}
