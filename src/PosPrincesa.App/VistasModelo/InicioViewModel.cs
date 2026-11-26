using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.App.VistasModelo;

/// <summary>Pedido pendiente en Inicio: el estado siempre con texto además del color (RN-08, sección 9).</summary>
public sealed class PedidoFilaViewModel(PedidoPendienteDto pedido, DateTime hoyLocal)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public PedidoPendienteDto Pedido { get; } = pedido;

    public string Cliente => Pedido.Cliente;

    public string Folio => $"Pedido {Pedido.Folio}";

    public string Detalle => Pedido.Detalle;

    public string Entrega => TextoEntrega(Pedido.EntregaLocal, hoyLocal);

    public string Total => Pedido.Total.ToString();

    public ClasificacionPedido Clasificacion => Pedido.Clasificacion;

    public string Estado => Pedido.Clasificacion switch
    {
        ClasificacionPedido.Atrasado => "Atrasado",
        ClasificacionPedido.Hoy => "Hoy",
        _ => "Próximo",
    };

    /// <summary>"Hoy, 12:00", "Mañana, 07:00", "Sábado, 08:00" o "12 nov, 08:00".</summary>
    internal static string TextoEntrega(DateTime entrega, DateTime hoy)
    {
        var dias = (entrega.Date - hoy.Date).Days;
        var dia = dias switch
        {
            0 => "Hoy",
            1 => "Mañana",
            -1 => "Ayer",
            > 1 and < 7 => Mayuscula(entrega.ToString("dddd", Espanol)),
            _ => entrega.ToString("d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal),
        };
        return $"{dia}, {entrega:HH:mm}";
    }

    private static string Mayuscula(string texto) => char.ToUpper(texto[0], Espanol) + texto[1..];
}

public sealed class CuentaFilaViewModel(CuentaInicioDto cuenta)
{
    public CuentaInicioDto Cuenta { get; } = cuenta;

    public TicketSaldoViewModel Ticket { get; } = new(cuenta.Ticket);

    public string Cliente => Cuenta.Cliente;

    public string Folio => $"Ticket {Cuenta.Ticket.Folio}";
}

/// <summary>
/// Pantalla 02 Inicio (RF-48 a RF-53): solo las dos listas y el buscador, sin estadísticas. F4 lleva al
/// buscador, que filtra ambas listas por cliente o folio sin mayúsculas ni acentos (RN-16).
/// </summary>
public sealed partial class InicioViewModel(IEjecutorServicios ejecutor, INavegacionService navegacion, IDialogoService dialogos, IReloj reloj)
    : ObservableObject, ICargable
{
    private IReadOnlyList<PedidoPendienteDto> _pedidos = [];
    private IReadOnlyList<CuentaInicioDto> _cuentas = [];

    public ObservableCollection<PedidoFilaViewModel> Pedidos { get; } = [];

    public ObservableCollection<CuentaFilaViewModel> Cuentas { get; } = [];

    [ObservableProperty]
    private string _busqueda = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private string _cuentaPedidos = "0";

    [ObservableProperty]
    private string _cuentaCuentas = "0";

    [ObservableProperty]
    private string? _sinCoincidencias;

    public event EventHandler? EnfocarBuscador;

    public async Task CargarAsync()
    {
        try
        {
            _pedidos = await ejecutor.EjecutarAsync<PedidoService, IReadOnlyList<PedidoPendienteDto>>(p => p.PendientesAsync());
            _cuentas = await ejecutor.EjecutarAsync<CuentasService, IReadOnlyList<CuentaInicioDto>>(c => c.PorCobrarAsync());
            Filtrar();
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudieron leer los pedidos y las cuentas. ({error.Message})";
        }
    }

    partial void OnBusquedaChanged(string value) => Filtrar();

    // RN-16: "121" encuentra "P-0121"; "beto" encuentra "Taquería Don Beto".
    private void Filtrar()
    {
        var hoy = reloj.AhoraLocal;
        Pedidos.Clear();
        foreach (var p in _pedidos.Where(p => BuscadorTexto.Coincide(Busqueda, p.Cliente, p.Folio.ToString())))
        {
            Pedidos.Add(new PedidoFilaViewModel(p, hoy));
        }

        Cuentas.Clear();
        foreach (var c in _cuentas.Where(c => BuscadorTexto.Coincide(Busqueda, c.Cliente, c.Ticket.Folio.ToString())))
        {
            Cuentas.Add(new CuentaFilaViewModel(c));
        }

        CuentaPedidos = Pedidos.Count.ToString(CultureInfo.InvariantCulture);
        CuentaCuentas = Cuentas.Count.ToString(CultureInfo.InvariantCulture);
        SinCoincidencias = !string.IsNullOrWhiteSpace(Busqueda) && Pedidos.Count == 0 && Cuentas.Count == 0
            ? $"No hay pedidos ni cuentas que coincidan con \"{Busqueda.Trim()}\"."
            : null;
    }

    [RelayCommand]
    private void Limpiar()
    {
        Busqueda = string.Empty;
        EnfocarBuscador?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>F4 Buscar (CLAUDE.md, sección 9).</summary>
    [RelayCommand]
    private void Buscar() => EnfocarBuscador?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void NuevoPedido() => navegacion.Mostrar(PedidoEditorViewModel.Nuevo(ejecutor, dialogos, null, AlTerminar));

    [RelayCommand]
    private void EditarPedido(PedidoFilaViewModel pedido) =>
        navegacion.Mostrar(PedidoEditorViewModel.Editar(ejecutor, dialogos, pedido.Pedido.Id, AlTerminar));

    /// <summary>RF-33: carga el pedido en Ventas con sus precios fijados.</summary>
    [RelayCommand]
    private async Task SurtirAsync(PedidoFilaViewModel pedido)
    {
        var id = pedido.Pedido.Id;
        var surtido = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.SurtirPedidoAsync(id));
        if (surtido.EsFalla)
        {
            Mensaje = surtido.MensajeError;
            return;
        }

        navegacion.IrA(Seccion.Ventas);
    }

    [RelayCommand]
    private void Abonar(CuentaFilaViewModel cuenta) =>
        navegacion.Mostrar(new AbonoViewModel(ejecutor, navegacion, cuenta.Cuenta.ClienteId, Seccion.Inicio));

    private void AlTerminar(string? aviso)
    {
        Aviso = aviso;
        Busqueda = string.Empty;
        navegacion.IrA(Seccion.Inicio);
    }
}
