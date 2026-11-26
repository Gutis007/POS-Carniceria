using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.App.VistasModelo;

public sealed class RepartoTicketViewModel(RepartoTicketDto ticket)
{
    public string Folio => ticket.Folio.ToString();

    public string Vencimiento => ticket.Estado == EstadoCuenta.Vencida
        ? $"Venció el {TicketSaldoViewModel.Fecha(ticket.Vencimiento)}"
        : $"Vence el {TicketSaldoViewModel.Fecha(ticket.Vencimiento)}";

    public string Debe => ticket.Debe.ToString();

    public string SeAbona => ticket.SeAbona.ToString();

    public string Queda => ticket.Queda.ToString();

    public bool Abonado => ticket.SeAbona.EsPositivo;
}

/// <summary>
/// Pantalla 06 Registrar abono (RF-35, RN-18). El reparto entre tickets lo calcula el servicio
/// mientras se escribe el monto; la pantalla solo lo muestra.
/// </summary>
public sealed partial class AbonoViewModel(IEjecutorServicios ejecutor, INavegacionService navegacion, int clienteId, Seccion volverA = Seccion.Clientes)
    : ObservableObject, ICargable
{
    public string TextoVolver => volverA == Seccion.Inicio ? "Volver a Inicio" : "Volver a Clientes";

    public ObservableCollection<RepartoTicketViewModel> Reparto { get; } = [];

    public ObservableCollection<OpcionViewModel> Montos { get; } = [];

    public IReadOnlyList<OpcionViewModel> Formas { get; } =
    [
        new("Efectivo", FormaPago.Efectivo) { Seleccionado = true },
        new("Tarjeta", FormaPago.Tarjeta),
        new("Transferencia", FormaPago.Transferencia),
    ];

    [ObservableProperty]
    private VistaAbonoDto? _vista;

    [ObservableProperty]
    private string _montoTexto = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RegistrarCommand))]
    private bool _ocupado;

    [ObservableProperty]
    private bool _registrado;

    public string Detalle => Vista is null
        ? string.Empty
        : Vista.TipoCliente is null ? $"Plazo de {Vista.PlazoDias} días" : $"{Vista.TipoCliente} · plazo de {Vista.PlazoDias} días";

    public string TextoAFavor => Vista is { SaldoAFavorGenerado.EsPositivo: true } ? $"{Vista.SaldoAFavorGenerado} quedan a su favor para su siguiente compra a crédito." : string.Empty;

    public async Task CargarAsync() => await ActualizarAsync(Dinero.Cero, primeraVez: true);

    partial void OnMontoTextoChanged(string value)
    {
        Mensaje = null;
        _ = ActualizarAsync(LectorDinero.Intentar(value, out var monto) ? monto : Dinero.Cero, primeraVez: false);
    }

    private async Task ActualizarAsync(Dinero monto, bool primeraVez)
    {
        try
        {
            var vista = await ejecutor.EjecutarAsync<CuentasService, Resultado<VistaAbonoDto>>(c => c.VistaAbonoAsync(clienteId, monto));
            if (vista.EsFalla)
            {
                Mensaje = vista.MensajeError;
                return;
            }

            Vista = vista.Valor;
            OnPropertyChanged(nameof(Detalle));
            OnPropertyChanged(nameof(TextoAFavor));
            Reparto.Clear();
            foreach (var fila in vista.Valor.Reparto)
            {
                Reparto.Add(new RepartoTicketViewModel(fila));
            }

            if (primeraVez)
            {
                Montos.Clear();
                if (vista.Valor.SaldoActual.EsPositivo)
                {
                    Montos.Add(new OpcionViewModel($"Pagar todo ({vista.Valor.SaldoActual})", vista.Valor.SaldoActual));
                }

                foreach (var m in CuentasService.MontosAbono)
                {
                    Montos.Add(new OpcionViewModel($"${m.Valor:N0}", m));
                }
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo calcular el abono. ({error.Message})";
        }
    }

    [RelayCommand]
    private void ElegirMonto(OpcionViewModel monto)
    {
        OpcionViewModel.Elegir(Montos, monto);
        MontoTexto = ((Dinero)monto.Valor!).Valor.ToString("0.00", CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void ElegirForma(OpcionViewModel forma) => OpcionViewModel.Elegir(Formas, forma);

    private bool PuedeRegistrar() => !Ocupado && !Registrado;

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync()
    {
        if (!LectorDinero.Intentar(MontoTexto, out var monto) || !monto.EsPositivo)
        {
            Mensaje = "Escribe cuánto abona el cliente, por ejemplo 1000.";
            return;
        }

        var forma = (FormaPago)Formas.Single(f => f.Seleccionado).Valor!;
        Ocupado = true;
        try
        {
            var abono = await ejecutor.EjecutarAsync<CuentasService, Resultado<AbonoRegistradoDto>>(c => c.RegistrarAbonoAsync(clienteId, monto, forma));
            if (abono.EsFalla)
            {
                Mensaje = abono.MensajeError;
                return;
            }

            Registrado = true;
            RegistrarCommand.NotifyCanExecuteChanged();
            var aFavor = abono.Valor.SaldoAFavorGenerado.EsPositivo ? $" Quedan {abono.Valor.SaldoAFavorGenerado} a su favor." : string.Empty;
            Aviso = $"Abono {abono.Valor.Folio} de {abono.Valor.Monto} registrado. Ahora debe {abono.Valor.NuevoSaldo}.{aFavor}";
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo registrar el abono. Inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Volver() => navegacion.IrA(volverA);
}

/// <summary>
/// Pantalla 05e Estado de cuenta (RF-38). Imprimir y guardar PDF esperan a D-05 y a verificar la
/// licencia de QuestPDF (CLAUDE.md, sección 2).
/// </summary>
public sealed partial class EstadoCuentaViewModel(IEjecutorServicios ejecutor, INavegacionService navegacion, int clienteId)
    : ObservableObject, ICargable
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public ObservableCollection<MovimientoViewModel> Movimientos { get; } = [];

    public ObservableCollection<TicketSaldoViewModel> Tickets { get; } = [];

    public IReadOnlyList<OpcionViewModel> Periodos { get; } =
    [
        new("Mes anterior y este", "predeterminado") { Seleccionado = true },
        new("Este mes", "mes"),
        new("Todo", "todo"),
    ];

    [ObservableProperty]
    private EstadoCuentaDto? _estado;

    [ObservableProperty]
    private string? _mensaje;

    public string TextoPeriodo => Estado is null ? string.Empty : $"Del {Fecha(Estado.Desde, true)} al {Fecha(Estado.Hasta, true)}";

    public string TextoEmitido => Estado is null ? string.Empty : $"Emitido: {Estado.EmitidoLocal.ToString("d MMM yyyy, HH:mm", Espanol).Replace(".", string.Empty, StringComparison.Ordinal)} · {Estado.EmitidoPor}";

    public string TextoPlazo => Estado is null ? string.Empty : Estado.LimiteCredito.EsCero ? "Sin crédito" : $"{Estado.PlazoDias} días";

    private (DateOnly Desde, DateOnly Hasta)? _periodo;

    /// <summary>La vista pide la ruta con el cuadro "Guardar como" de Windows.</summary>
    public Func<string, string?>? PedirRuta { get; set; }

    public async Task CargarAsync() => await ElegirPeriodoAsync(Periodos[0]);

    /// <summary>RF-38, D-62: guarda en PDF lo que se ve en pantalla.</summary>
    [RelayCommand]
    private async Task GuardarPdfAsync()
    {
        if (Estado is not { } estado || _periodo is not { } periodo)
        {
            return;
        }

        var nombre = $"Estado de cuenta - {estado.Cliente} - {estado.Hasta:yyyy-MM-dd}.pdf";
        foreach (var invalido in System.IO.Path.GetInvalidFileNameChars())
        {
            nombre = nombre.Replace(invalido, '-');
        }

        if (PedirRuta?.Invoke(nombre) is not { } ruta)
        {
            return;
        }

        Mensaje = null;
        var guardado = await ejecutor.EjecutarAsync<CuentasService, Resultado>(c => c.GuardarEstadoCuentaPdfAsync(clienteId, periodo.Desde, periodo.Hasta, ruta));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Aviso = $"PDF guardado en {ruta}";
    }

    [ObservableProperty]
    private string? _aviso;

    [RelayCommand]
    private async Task ElegirPeriodoAsync(OpcionViewModel periodo)
    {
        OpcionViewModel.Elegir(Periodos, periodo);
        try
        {
            var estado = await ejecutor.EjecutarAsync<CuentasService, Resultado<EstadoCuentaDto>>(c =>
            {
                var (desde, hasta) = c.PeriodoPredeterminado();
                desde = (string)periodo.Valor! switch
                {
                    "mes" => new DateOnly(hasta.Year, hasta.Month, 1),
                    "todo" => new DateOnly(2000, 1, 1),
                    _ => desde,
                };
                _periodo = (desde, hasta);
                return c.EstadoCuentaAsync(clienteId, desde, hasta);
            });
            if (estado.EsFalla)
            {
                Mensaje = estado.MensajeError;
                return;
            }

            Estado = estado.Valor;
            OnPropertyChanged(nameof(TextoPeriodo));
            OnPropertyChanged(nameof(TextoEmitido));
            OnPropertyChanged(nameof(TextoPlazo));
            Movimientos.Clear();
            foreach (var m in estado.Valor.Movimientos)
            {
                Movimientos.Add(new MovimientoViewModel(m));
            }

            Tickets.Clear();
            foreach (var t in estado.Valor.TicketsPendientes)
            {
                Tickets.Add(new TicketSaldoViewModel(t));
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo armar el estado de cuenta. ({error.Message})";
        }
    }

    [RelayCommand]
    private void Volver() => navegacion.IrA(Seccion.Clientes);

    private static string Fecha(DateOnly fecha, bool conAnio) =>
        fecha.Year <= 2000 ? "inicio" : fecha.ToString(conAnio ? "d 'de' MMMM 'de' yyyy" : "d MMM", Espanol);
}
