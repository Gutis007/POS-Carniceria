using System.Windows.Controls;
using Microsoft.Win32;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class AjustesView : UserControl
{
    public AjustesView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is AjustesViewModel vm)
            {
                vm.PedirImagen = PedirImagen;
                vm.PedirCarpeta = PedirCarpeta;
                vm.PedirRespaldo = PedirRespaldo;
            }
        };
    }

    private static string? PedirImagen()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Elegir el logo del negocio",
            Filter = "Imagen PNG o JPG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    // D-88: siempre se elige la carpeta, normalmente la memoria USB.
    private static string? PedirCarpeta()
    {
        var dialogo = new OpenFolderDialog
        {
            Title = "Elige la memoria USB o la carpeta donde guardar el respaldo",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyComputer),
        };
        return dialogo.ShowDialog() == true ? dialogo.FolderName : null;
    }

    private static string? PedirRespaldo()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Buscar un respaldo",
            Filter = "Respaldo del punto de venta (*.db)|*.db",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyComputer),
        };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }
}
