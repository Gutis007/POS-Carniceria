using System.ComponentModel;

namespace PosPrincesa.App.Navegacion;

public interface INavegacionService : INotifyPropertyChanged
{
    Seccion? SeccionActual { get; }

    // ViewModel visible; su vista se elige con las DataTemplates de Recursos/Plantillas.xaml.
    object? VistaModeloActual { get; }

    void IrA(Seccion seccion);

    /// <summary>Muestra una pantalla que no está en el menú, como Acceso.</summary>
    void Mostrar(object vistaModelo);
}

/// <summary>ViewModel que carga sus datos al mostrarse.</summary>
public interface ICargable
{
    Task CargarAsync();
}
