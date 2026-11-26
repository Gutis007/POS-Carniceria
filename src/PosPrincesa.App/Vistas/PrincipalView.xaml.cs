using System.Windows;
using System.Windows.Input;
using PosPrincesa.App.VistasModelo;

namespace PosPrincesa.App.Vistas;

public partial class PrincipalView : Window
{
    public PrincipalView(PrincipalViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // D-100: el lector escribe donde esté el foco (también en el menú); aquí se reconoce y se manda a Ventas o Catálogo.
        DetectorEscaner.Conectar(this, () => viewModel.ReceptorEscaneo is { } receptor ? codigo => _ = receptor.EscanearAsync(codigo) : null);
    }

    // D-96: F11 alterna entre pantalla completa sin bordes y ventana normal, en cualquier pantalla.
    private void AlPresionarTecla(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            Alternar();
            e.Handled = true;
        }
    }

    // D-97: sin barra de título no hay X; se pregunta antes para no perder por un clic la venta en captura.
    private void AlSalir(object sender, RoutedEventArgs e)
    {
        var respuesta = MessageBox.Show(
            this,
            "¿Cerrar el programa? Lo cobrado ya está guardado; una venta que no has cobrado se pierde. El turno sigue abierto hasta que hagas el corte.",
            "Salir",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (respuesta == MessageBoxResult.Yes)
        {
            Close();
        }
    }

    private void AlternarPantallaCompleta(object sender, RoutedEventArgs e) => Alternar();

    private void Alternar()
    {
        if (WindowStyle == WindowStyle.None)
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = WindowState.Normal;

            // La ventana nunca más grande que la pantalla (por ejemplo 1366 × 768), centrada.
            var area = SystemParameters.WorkArea;
            Width = Math.Max(MinWidth, Math.Min(1280, area.Width));
            Height = Math.Max(MinHeight, Math.Min(820, area.Height));
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
            Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
            return;
        }

        // Windows solo cubre la barra de tareas si el estilo cambia antes de maximizar.
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
    }
}
