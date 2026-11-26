using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.App.VistasModelo;

public sealed partial class ClienteFilaViewModel(ClienteFilaDto cliente) : ObservableObject
{
    public ClienteFilaDto Cliente { get; } = cliente;

    public string Nombre => Cliente.Nombre;

    public string Tipo => Cliente.TipoCliente;

    public string Saldo => Cliente.Saldo.ToString();

    public bool Debe => Cliente.Saldo.EsPositivo;
}

/// <summary>Ticket con saldo (RN-09): el estado siempre con texto además del color (sección 9).</summary>
public sealed class TicketSaldoViewModel(TicketSaldoDto ticket)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public TicketSaldoDto Ticket { get; } = ticket;

    public string Folio => Ticket.Folio.ToString();

    public string Detalle => Ticket.Estado == EstadoCuenta.Vencida
        ? $"Venció el {Fecha(Ticket.Vencimiento)} · {Ticket.DiasAtraso} {(Ticket.DiasAtraso == 1 ? "día" : "días")} de atraso"
        : $"Vence el {Fecha(Ticket.Vencimiento)}";

    public string Saldo => Ticket.Saldo.ToString();

    public string Estado => Texto.Estado(Ticket.Estado);

    public EstadoCuenta EstadoCuenta => Ticket.Estado;

    internal static string Fecha(DateOnly fecha) => fecha.ToString("d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
}

public sealed class MovimientoViewModel(MovimientoClienteDto movimiento)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public MovimientoClienteDto Movimiento { get; } = movimiento;

    public string Fecha => Movimiento.FechaLocal.ToString("d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);

    public string Concepto => string.IsNullOrEmpty(Movimiento.Folio) ? Movimiento.Concepto : $"{Movimiento.Concepto} {Movimiento.Folio}";

    public string Monto => Movimiento.Cargo is { } cargo ? $"+{cargo}" : $"−{Movimiento.Abono}";

    public string Cargo => Movimiento.Cargo?.ToString() ?? string.Empty;

    public string Abono => Movimiento.Abono?.ToString() ?? string.Empty;

    public string Saldo => Movimiento.Saldo.ToString();

    public string FolioMovimiento => Movimiento.Folio;

    public string ConceptoSolo => Movimiento.Concepto;
}

public sealed class PrecioEspecialViewModel(PrecioEspecialDto precio)
{
    public PrecioEspecialDto Precio { get; } = precio;

    public string Producto => Precio.Producto;

    public string Texto => $"{Precio.Precio}/{(Precio.Unidad == UnidadVenta.Kilo ? "kg" : "pza")}";

    public string Lista => $"lista: {Precio.PrecioLista}";
}

/// <summary>
/// Pantallas 05 y 05h Clientes (RF-12 a RF-14). Lo que el Cajero no puede hacer se ve con candado y
/// "Solo el dueño"; además lo valida el servicio (sección 7).
/// </summary>
public sealed partial class ClientesViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos, INavegacionService navegacion)
    : ObservableObject, ICargable
{
    private IReadOnlyList<ClienteFilaDto> _todos = [];
    private int? _marcado;

    public ObservableCollection<ClienteFilaViewModel> Clientes { get; } = [];

    public ObservableCollection<TicketSaldoViewModel> Tickets { get; } = [];

    public ObservableCollection<PrecioEspecialViewModel> PreciosEspeciales { get; } = [];

    public ObservableCollection<MovimientoViewModel> Movimientos { get; } = [];

    [ObservableProperty]
    private string _busqueda = string.Empty;

    [ObservableProperty]
    private ClienteFilaViewModel? _seleccionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitulo), nameof(TextoPlazo), nameof(HayDetalle))]
    private ClienteDetalleDto? _detalle;

    [ObservableProperty]
    private bool _puedeCambiarCredito;

    [ObservableProperty]
    private bool _puedeDarDeBaja;

    [ObservableProperty]
    private string _textoDadosDeBaja = string.Empty;

    [ObservableProperty]
    private string _cuenta = "0";

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    private string? _aviso;

    public bool HayDetalle => Detalle is not null;

    public string Subtitulo => Detalle is null
        ? string.Empty
        : string.Join(" · ", new[] { Detalle.TipoCliente, Detalle.Lista, Detalle.Telefono is null ? null : $"Tel. {Detalle.Telefono}" }.Where(t => !string.IsNullOrEmpty(t)));

    public string TextoPlazo => Detalle is null ? string.Empty : Detalle.LimiteCredito.EsCero ? "Sin crédito" : $"{Detalle.PlazoDias} días";

    public async Task CargarAsync()
    {
        try
        {
            var lista = await ejecutor.EjecutarAsync<ClienteService, ClientesDto>(c => c.ListaAsync());
            _todos = lista.Clientes;
            PuedeCambiarCredito = lista.PuedeCambiarCredito;
            PuedeDarDeBaja = lista.PuedeDarDeBaja;
            TextoDadosDeBaja = $"Ver clientes dados de baja ({lista.DadosDeBaja})";
            Filtrar();
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo leer la lista de clientes. ({error.Message})";
        }
    }

    partial void OnBusquedaChanged(string value) => Filtrar();

    // Como el buscador de Inicio (RN-16): sin mayúsculas ni acentos, coincidencia parcial.
    private void Filtrar()
    {
        Clientes.Clear();
        foreach (var cliente in _todos.Where(c => string.IsNullOrWhiteSpace(Busqueda) || BuscadorTexto.Coincide(Busqueda, c.Nombre)))
        {
            Clientes.Add(new ClienteFilaViewModel(cliente));
        }

        Cuenta = Clientes.Count.ToString(CultureInfo.InvariantCulture);
        Seleccionado = Clientes.FirstOrDefault(c => c.Cliente.Id == _marcado) ?? Clientes.FirstOrDefault();
        if (Seleccionado is null)
        {
            Detalle = null;
        }
    }

    partial void OnSeleccionadoChanged(ClienteFilaViewModel? value)
    {
        if (value is not null)
        {
            _marcado = value.Cliente.Id;
            _ = CargarDetalleAsync(value.Cliente.Id);
        }
    }

    private async Task CargarDetalleAsync(int clienteId)
    {
        try
        {
            var detalle = await ejecutor.EjecutarAsync<ClienteService, Resultado<ClienteDetalleDto>>(c => c.DetalleAsync(clienteId));
            if (detalle.EsFalla)
            {
                Mensaje = detalle.MensajeError;
                return;
            }

            Detalle = detalle.Valor;
            Reemplazar(Tickets, detalle.Valor.Tickets.Select(t => new TicketSaldoViewModel(t)));
            Reemplazar(PreciosEspeciales, detalle.Valor.PreciosEspeciales.Select(p => new PrecioEspecialViewModel(p)));
            Reemplazar(Movimientos, detalle.Valor.MovimientosRecientes.Select(m => new MovimientoViewModel(m)));
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo leer el cliente. ({error.Message})";
        }
    }

    private static void Reemplazar<T>(ObservableCollection<T> coleccion, IEnumerable<T> elementos)
    {
        coleccion.Clear();
        foreach (var elemento in elementos)
        {
            coleccion.Add(elemento);
        }
    }

    private async Task RecargarAsync(string? aviso = null)
    {
        await CargarAsync();
        Aviso = aviso;
    }

    [RelayCommand]
    private async Task NuevoClienteAsync()
    {
        var id = await dialogos.MostrarAsync(new ClienteEditorDialogViewModel(ejecutor, null, PuedeCambiarCredito));
        if (id is { } nuevo)
        {
            _marcado = nuevo;
            Busqueda = string.Empty;
            await RecargarAsync("Cliente guardado.");
        }
    }

    [RelayCommand]
    private async Task EditarAsync()
    {
        if (Detalle is null)
        {
            return;
        }

        if (await dialogos.MostrarAsync(new ClienteEditorDialogViewModel(ejecutor, Detalle, PuedeCambiarCredito)) is not null)
        {
            await RecargarAsync("Cambios guardados.");
        }
    }

    [RelayCommand]
    private async Task DarDeBajaAsync()
    {
        if (Detalle is not { } detalle || !PuedeDarDeBaja)
        {
            return;
        }

        var revision = await ejecutor.EjecutarAsync<ClienteService, Resultado<RevisionBajaDto>>(c => c.RevisarBajaAsync(detalle.Id));
        if (revision.EsFalla)
        {
            Mensaje = revision.MensajeError;
            return;
        }

        if (await dialogos.MostrarAsync(new BajaClienteDialogViewModel(ejecutor, detalle.Id, revision.Valor)))
        {
            _marcado = null;
            await RecargarAsync($"{detalle.Nombre} quedó dado de baja. Su historial se conserva.");
        }
    }

    [RelayCommand]
    private async Task VerDadosDeBajaAsync()
    {
        if (await dialogos.MostrarAsync(new ClientesBajaDialogViewModel(ejecutor, PuedeDarDeBaja)))
        {
            await RecargarAsync("Cliente reactivado.");
        }
    }

    [RelayCommand]
    private async Task AgregarPrecioEspecialAsync()
    {
        if (Detalle is not { } detalle || !PuedeCambiarCredito)
        {
            return;
        }

        var productos = await ejecutor.EjecutarAsync<ClienteService, Resultado<IReadOnlyList<ProductoPrecioEspecialDto>>>(c => c.ProductosParaPrecioEspecialAsync(detalle.Id));
        if (productos.EsFalla)
        {
            Mensaje = productos.MensajeError;
            return;
        }

        if (await dialogos.MostrarAsync(new PrecioEspecialDialogViewModel(ejecutor, detalle, productos.Valor)))
        {
            await CargarDetalleAsync(detalle.Id);
            Aviso = "Precio especial guardado.";
        }
    }

    [RelayCommand]
    private async Task QuitarPrecioEspecialAsync(PrecioEspecialViewModel precio)
    {
        if (Detalle is not { } detalle || !PuedeCambiarCredito)
        {
            return;
        }

        var productoId = precio.Precio.ProductoId;
        var quitado = await ejecutor.EjecutarAsync<ClienteService, Resultado>(c => c.QuitarPrecioEspecialAsync(detalle.Id, productoId));
        if (quitado.EsFalla)
        {
            Mensaje = quitado.MensajeError;
            return;
        }

        await CargarDetalleAsync(detalle.Id);
        Aviso = $"Se quitó el precio especial de {precio.Producto}.";
    }

    [RelayCommand]
    private void Abonar()
    {
        if (Detalle is { } detalle)
        {
            navegacion.Mostrar(new AbonoViewModel(ejecutor, navegacion, detalle.Id));
        }
    }

    /// <summary>Pantalla 07 con el cliente ya elegido; al terminar regresa a Clientes.</summary>
    [RelayCommand]
    private void NuevoPedido()
    {
        if (Detalle is { } detalle)
        {
            navegacion.Mostrar(PedidoEditorViewModel.Nuevo(ejecutor, dialogos, detalle.Id, aviso =>
            {
                Aviso = aviso;
                navegacion.IrA(Seccion.Clientes);
            }));
        }
    }

    [RelayCommand]
    private void EstadoDeCuenta()
    {
        if (Detalle is { } detalle)
        {
            navegacion.Mostrar(new EstadoCuentaViewModel(ejecutor, navegacion, detalle.Id));
        }
    }
}
