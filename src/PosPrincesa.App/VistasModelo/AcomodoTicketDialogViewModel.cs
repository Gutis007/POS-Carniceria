using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Impresion;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.App.VistasModelo;

/// <summary>Una sección en la lista "Orden del ticket", con su lugar.</summary>
public sealed class SeccionTicketViewModel(SeccionTicket seccion, int lugar, int total)
{
    public SeccionTicket Seccion { get; } = seccion;

    public string Texto { get; } = $"{lugar}. {DisenoTicket.Nombre(seccion)}";

    public string NombreSubir { get; } = $"Subir {DisenoTicket.Nombre(seccion)}";

    public string NombreBajar { get; } = $"Bajar {DisenoTicket.Nombre(seccion)}";

    public bool PuedeSubir { get; } = lugar > 1;

    public bool PuedeBajar { get; } = lugar < total;
}

/// <summary>Renglón de la vista previa: el mismo texto que sale en la impresora térmica.</summary>
public sealed class RenglonVistaViewModel(RenglonImpreso renglon)
{
    public string Texto { get; } = renglon.Texto;

    public HorizontalAlignment Alineacion { get; } = renglon.Centrado ? HorizontalAlignment.Center : HorizontalAlignment.Left;

    public FontWeight Peso { get; } = renglon.Negritas || renglon.Tamano == TamanoRenglon.Grande ? FontWeights.Bold : FontWeights.Normal;

    /// <summary>Grande = doble ancho y doble alto; AltoDoble = solo doble alto.</summary>
    public double EscalaX { get; } = renglon.Tamano == TamanoRenglon.Grande ? 2 : 1;

    public double EscalaY { get; } = renglon.Tamano == TamanoRenglon.Normal ? 1 : 2;
}

/// <summary>
/// D-115: "Acomodo del ticket" en Ajustes → Ticket e impresora. El Dueño ordena las secciones, elige qué datos
/// se imprimen y el tamaño y la alineación, con una vista previa. Lo guarda <see cref="AjustesService"/>.
/// </summary>
public sealed partial class AcomodoTicketDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;
    private readonly string _nombre;
    private readonly string? _encabezado;
    private readonly string? _pie;
    private readonly int? _anchoPapel;
    private bool _cargando;

    public AcomodoTicketDialogViewModel(
        IEjecutorServicios ejecutor, DisenoTicket actual, string nombre, string? encabezado, string? pie, int? anchoPapel)
    {
        _ejecutor = ejecutor;
        _nombre = nombre;
        _encabezado = encabezado;
        _pie = pie;
        _anchoPapel = anchoPapel;
        TextoPapel = $"Papel de {anchoPapel ?? 58} mm{(anchoPapel is null ? " (sin impresora elegida)" : string.Empty)}";

        // Consolas de 13 px mide unos 7.2 px por letra: el recuadro tiene el ancho de las columnas del papel.
        AnchoVista = ArmadorTicket.Columnas(anchoPapel ?? 58) * 7.2;
        Poner(actual);
    }

    /// <summary>El acomodo elegido; Ajustes lo toma al cerrar con "Guardar".</summary>
    public DisenoTicket Diseno { get; private set; } = DisenoTicket.Predeterminado;

    public ObservableCollection<SeccionTicketViewModel> Secciones { get; } = [];

    public ObservableCollection<RenglonVistaViewModel> VistaPrevia { get; } = [];

    public string TextoPapel { get; }

    public double AnchoVista { get; }

    [ObservableProperty] private bool _mostrarFechaHora;
    [ObservableProperty] private bool _mostrarCajero;
    [ObservableProperty] private bool _mostrarCliente;
    [ObservableProperty] private bool _mostrarPrecioUnitario;
    [ObservableProperty] private bool _mostrarPago;
    [ObservableProperty] private bool _mostrarCambio;
    [ObservableProperty] private bool _nombreGrande;
    [ObservableProperty] private bool _totalGrande;
    [ObservableProperty] private bool _encabezadoCentrado;
    [ObservableProperty] private bool _pieCentrado;
    [ObservableProperty] private string? _mensaje;

    partial void OnMostrarFechaHoraChanged(bool value) => Actualizar();

    partial void OnMostrarCajeroChanged(bool value) => Actualizar();

    partial void OnMostrarClienteChanged(bool value) => Actualizar();

    partial void OnMostrarPrecioUnitarioChanged(bool value) => Actualizar();

    partial void OnMostrarPagoChanged(bool value) => Actualizar();

    partial void OnMostrarCambioChanged(bool value) => Actualizar();

    partial void OnNombreGrandeChanged(bool value) => Actualizar();

    partial void OnTotalGrandeChanged(bool value) => Actualizar();

    partial void OnEncabezadoCentradoChanged(bool value) => Actualizar();

    partial void OnPieCentradoChanged(bool value) => Actualizar();

    [RelayCommand]
    private void Subir(SeccionTicketViewModel fila) => Poner(Diseno.Mover(fila.Seccion, -1));

    [RelayCommand]
    private void Bajar(SeccionTicketViewModel fila) => Poner(Diseno.Mover(fila.Seccion, +1));

    [RelayCommand]
    private void Restablecer() => Poner(DisenoTicket.Predeterminado);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var diseno = Diseno;
        var guardado = await _ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.GuardarDisenoTicketAsync(diseno));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);

    private void Poner(DisenoTicket d)
    {
        _cargando = true;
        MostrarFechaHora = d.MostrarFechaHora;
        MostrarCajero = d.MostrarCajero;
        MostrarCliente = d.MostrarCliente;
        MostrarPrecioUnitario = d.MostrarPrecioUnitario;
        MostrarPago = d.MostrarPago;
        MostrarCambio = d.MostrarCambio;
        NombreGrande = d.NombreGrande;
        TotalGrande = d.TotalGrande;
        EncabezadoCentrado = d.AlineacionEncabezado == AlineacionTicket.Centrado;
        PieCentrado = d.AlineacionPie == AlineacionTicket.Centrado;
        _cargando = false;

        Secciones.Clear();
        for (var i = 0; i < d.Orden.Count; i++)
        {
            Secciones.Add(new SeccionTicketViewModel(d.Orden[i], i + 1, d.Orden.Count));
        }

        Diseno = d;
        Actualizar();
    }

    private void Actualizar()
    {
        if (_cargando)
        {
            return;
        }

        Diseno = Diseno with
        {
            MostrarFechaHora = MostrarFechaHora,
            MostrarCajero = MostrarCajero,
            MostrarCliente = MostrarCliente,
            MostrarPrecioUnitario = MostrarPrecioUnitario,
            MostrarPago = MostrarPago,
            MostrarCambio = MostrarCambio,
            NombreGrande = NombreGrande,
            TotalGrande = TotalGrande,
            AlineacionEncabezado = EncabezadoCentrado ? AlineacionTicket.Centrado : AlineacionTicket.Izquierda,
            AlineacionPie = PieCentrado ? AlineacionTicket.Centrado : AlineacionTicket.Izquierda,
        };
        Mensaje = null;
        VistaPrevia.Clear();
        foreach (var r in ArmadorTicket.VistaPrevia(Diseno, _nombre, _encabezado, _pie, _anchoPapel, DateTime.Now))
        {
            VistaPrevia.Add(new RenglonVistaViewModel(r));
        }
    }
}
