using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.App.VistasModelo;

// ============ F2 Cliente ============

/// <summary>F2: mostrador, un tipo de cliente o un cliente registrado (RF-17). Se elige al empezar la venta (D-36).</summary>
public sealed partial class ClienteVentaDialogViewModel(IReadOnlyList<OpcionClienteDto> opciones, string titulo = "¿A quién le vendes?")
    : DialogoViewModel<OpcionClienteDto>
{
    public string Titulo { get; } = titulo;

    public IReadOnlyList<OpcionClienteDto> Opciones { get; } = opciones;

    [RelayCommand]
    private void Elegir(OpcionClienteDto opcion) => Cerrar(opcion);

    [RelayCommand]
    private void Cancelar() => Cerrar(null);
}

// ============ F5 Descuento ============

/// <summary>Lo que devuelve la ventana de descuento: quitar el que hay o pedir uno nuevo.</summary>
public sealed record DescuentoPedido(bool Quitar, SolicitudDescuento? Solicitud);

/// <summary>F5 Descuento (RF-19). La ventana solo lee lo escrito; el límite lo revisa el servicio (RN-04).</summary>
public sealed partial class DescuentoDialogViewModel : DialogoViewModel<DescuentoPedido>
{
    public DescuentoDialogViewModel(Dinero subtotal, string? motivoActual)
    {
        Subtotal = subtotal.ToString();
        HayDescuento = motivoActual is not null;
        Tipos[0].Seleccionado = true;
    }

    public string Subtotal { get; }

    public bool HayDescuento { get; }

    public IReadOnlyList<OpcionViewModel> Tipos { get; } =
    [
        new("Porcentaje (%)", TipoDescuento.Porcentaje),
        new("Monto ($)", TipoDescuento.Monto),
    ];

    [ObservableProperty]
    private string _valorTexto = string.Empty;

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private void ElegirTipo(OpcionViewModel tipo) => OpcionViewModel.Elegir(Tipos, tipo);

    [RelayCommand]
    private void Aplicar()
    {
        var limpio = ValorTexto.Replace("$", string.Empty, StringComparison.Ordinal).Replace("%", string.Empty, StringComparison.Ordinal).Trim();
        if (!decimal.TryParse(limpio, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor))
        {
            Mensaje = "Escribe el descuento con números, por ejemplo 10 o 50.00.";
            return;
        }

        var tipo = (TipoDescuento)Tipos.Single(t => t.Seleccionado).Valor!;
        Cerrar(new DescuentoPedido(false, new SolicitudDescuento(tipo, valor, Motivo)));
    }

    [RelayCommand]
    private void Quitar() => Cerrar(new DescuentoPedido(true, null));

    [RelayCommand]
    private void Cancelar() => Cerrar(null);
}

// ============ 10 Autorización del dueño ============

public sealed record Autorizado(int DuenoId);

/// <summary>
/// Pantalla 10 Autorización del dueño (sección 7). El PIN lo revisa <see cref="AutorizacionService"/>,
/// que anota en la bitácora la autorización concedida o negada.
/// </summary>
public sealed partial class AutorizacionDialogViewModel(
    IEjecutorServicios ejecutor,
    string razon,
    string accion,
    string detalle,
    IReadOnlyList<(string Etiqueta, string Valor)> datos) : DialogoViewModel<Autorizado>
{
    public string Razon { get; } = razon;

    public IReadOnlyList<DatoAutorizacion> Datos { get; } = datos.Select(d => new DatoAutorizacion(d.Etiqueta, d.Valor)).ToList();

    /// <summary>Lo escribe la vista desde el PasswordBox; nunca se muestra.</summary>
    public string Pin { get; set; } = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AutorizarCommand))]
    private bool _ocupado;

    private bool PuedeAutorizar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeAutorizar))]
    private async Task AutorizarAsync()
    {
        Ocupado = true;
        try
        {
            var pin = Pin;
            var resultado = await ejecutor.EjecutarAsync<AutorizacionService, Resultado<int>>(a => a.AutorizarAsync(pin, accion, detalle));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Cerrar(new Autorizado(resultado.Valor));
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo revisar el PIN. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void NoAutorizar() => Cerrar(null);
}

public sealed record DatoAutorizacion(string Etiqueta, string Valor);

// ============ 03b Cobrar ============

/// <summary>Pantalla 03b Cobrar venta (RF-21, RF-22, RF-25): efectivo, tarjeta o transferencia.</summary>
public sealed partial class CobroDialogViewModel : DialogoViewModel<CobroDto>
{
    private readonly IEjecutorServicios _ejecutor;
    private readonly Dinero _total;

    public CobroDialogViewModel(IEjecutorServicios ejecutor, EstadoVentaDto estado, FormaPago forma)
    {
        _ejecutor = ejecutor;
        _total = estado.Total;
        Total = estado.Total.ToString();
        Encabezado = $"Cliente: {estado.Cliente ?? estado.TipoCliente ?? "Sin cliente"} · {estado.Renglones.Count} renglones";
        Formas =
        [
            new("Efectivo", FormaPago.Efectivo),
            new("Tarjeta", FormaPago.Tarjeta),
            new("Transferencia", FormaPago.Transferencia),
        ];
        (Formas.FirstOrDefault(f => (FormaPago)f.Valor! == forma) ?? Formas[0]).Seleccionado = true;
        // D-50 (Q-22): el monto exacto y billetes fijos.
        Montos = VentaService.BilletesCobro
            .Select(m => new OpcionViewModel($"${m.Valor:N0}", m))
            .Prepend(new OpcionViewModel($"Exacto {estado.Total}", estado.Total))
            .ToList();
    }

    public string Total { get; }

    public string Encabezado { get; }

    public IReadOnlyList<OpcionViewModel> Formas { get; }

    public IReadOnlyList<OpcionViewModel> Montos { get; }

    public bool EsEfectivo => (FormaPago)Formas.Single(f => f.Seleccionado).Valor! == FormaPago.Efectivo;

    [ObservableProperty]
    private string _recibidoTexto = string.Empty;

    [ObservableProperty]
    private string _cambioTexto = "—";

    [ObservableProperty]
    private string _etiquetaCambio = "Cambio a entregar";

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmarCommand))]
    private bool _ocupado;

    public event EventHandler? EnfocarRecibido;

    [RelayCommand]
    private void ElegirForma(OpcionViewModel forma)
    {
        OpcionViewModel.Elegir(Formas, forma);
        OnPropertyChanged(nameof(EsEfectivo));
        Mensaje = null;
        if (EsEfectivo)
        {
            EnfocarRecibido?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    private void ElegirMonto(OpcionViewModel monto)
    {
        OpcionViewModel.Elegir(Montos, monto);
        RecibidoTexto = ((Dinero)monto.Valor!).Valor.ToString("N2", CultureInfo.InvariantCulture);
    }

    partial void OnRecibidoTextoChanged(string value)
    {
        Mensaje = null;
        if (!LectorDinero.Intentar(value, out var recibido))
        {
            CambioTexto = "—";
            EtiquetaCambio = "Cambio a entregar";
            return;
        }

        var cambio = VentaService.Cambio(_total, recibido);
        (EtiquetaCambio, CambioTexto) = cambio.EsNegativo
            ? ("Faltan", (-cambio).ToString())
            : ("Cambio a entregar", cambio.ToString());
    }

    private bool PuedeConfirmar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync()
    {
        var forma = (FormaPago)Formas.Single(f => f.Seleccionado).Valor!;
        Dinero? recibido = null;
        if (forma == FormaPago.Efectivo)
        {
            if (!LectorDinero.Intentar(RecibidoTexto, out var efectivo))
            {
                Mensaje = "Escribe con cuánto paga el cliente, por ejemplo 1000.";
                EnfocarRecibido?.Invoke(this, EventArgs.Empty);
                return;
            }

            recibido = efectivo;
        }

        Ocupado = true;
        try
        {
            var cobro = await _ejecutor.EjecutarAsync<VentaService, Resultado<CobroDto>>(v => v.CobrarAsync(forma, recibido, null));
            if (cobro.EsFalla)
            {
                Mensaje = cobro.MensajeError;
                return;
            }

            Cerrar(cobro.Valor);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo cobrar. La venta sigue en captura; inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Volver() => Cerrar(null);
}

// ============ 03d Venta a crédito ============

/// <summary>Pantalla 03d Venta a crédito (RF-34, RF-36). Si pasa el límite, pide el PIN del Dueño.</summary>
public sealed partial class VentaCreditoDialogViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos, CreditoVentaDto credito)
    : DialogoViewModel<CobroDto>
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public CreditoVentaDto Credito { get; } = credito;

    public string Detalle => Credito.TipoCliente is null ? $"Plazo {Credito.PlazoDias} días" : $"{Credito.TipoCliente} · plazo {Credito.PlazoDias} días";

    public string Vence => Credito.Vencimiento.ToString("dddd d 'de' MMMM", Espanol);

    public string Aviso => Credito.RequiereAutorizacion
        ? "Con esta venta pasa su límite de crédito. Para confirmarla hace falta el PIN del dueño."
        : "El ticket sale con la leyenda \"Venta a crédito\".";

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmarCommand))]
    private bool _ocupado;

    private bool PuedeConfirmar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync()
    {
        Ocupado = true;
        try
        {
            var cobro = await ejecutor.EjecutarAsync<VentaService, Resultado<CobroDto>>(v => v.CobrarAsync(FormaPago.Credito, null, null));
            if (cobro.EsFalla && cobro.Errores.Any(e => e.Codigo == CodigosVenta.CreditoRequiereAutorizacion))
            {
                var autorizo = await dialogos.MostrarAsync(new AutorizacionDialogViewModel(
                    ejecutor,
                    cobro.MensajeError,
                    AccionBitacora.CreditoSobreLimite,
                    $"{Credito.Cliente}: saldo {Credito.SaldoDespues}, límite {Credito.Limite}",
                    [("Cliente", Credito.Cliente), ("Saldo después de la venta", Credito.SaldoDespues.ToString()), ("Límite de crédito", Credito.Limite.ToString())]));
                if (autorizo is null)
                {
                    Mensaje = "No se autorizó. Cobra de otra forma o vuelve a la venta.";
                    return;
                }

                var duenoId = autorizo.DuenoId;
                cobro = await ejecutor.EjecutarAsync<VentaService, Resultado<CobroDto>>(v => v.CobrarAsync(FormaPago.Credito, null, duenoId));
            }

            if (cobro.EsFalla)
            {
                Mensaje = cobro.MensajeError;
                return;
            }

            Cerrar(cobro.Valor);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo registrar la venta. Sigue en captura; inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Volver() => Cerrar(null);
}

// ============ 03c Venta cobrada ============

public enum SiguientePaso
{
    NuevaVenta,
    Reimprimir,
}

/// <summary>Pantalla 03c Venta cobrada (RF-28): el cambio en grande y cómo queda el ticket.</summary>
public sealed partial class VentaCobradaDialogViewModel(CobroDto cobro, EstadoVentaDto venta)
    : DialogoViewModel<SiguientePaso>
{
    public CobroDto Cobro { get; } = cobro;

    public EstadoVentaDto Venta { get; } = venta;

    public bool EsEfectivo => Cobro.FormaPago == FormaPago.Efectivo;

    public string Encabezado => $"Folio {Cobro.Folio} · {Mayuscula(VentaService.Texto(Cobro.FormaPago))}";

    public string TituloGrande => EsEfectivo ? "Entrega de cambio" : $"Cobrada con {VentaService.Texto(Cobro.FormaPago)}";

    public string MontoGrande => EsEfectivo ? Cobro.Cambio.ToString() : Cobro.Total.ToString();

    public string TextoImpresion => Cobro.TicketImpreso
        ? "Ticket enviado a la impresora. La venta quedó guardada en esta computadora."
        : Cobro.AvisoImpresion ?? "La venta quedó guardada en esta computadora. No hay impresora configurada, así que no salió ticket.";

    public string Cliente => Venta.Cliente ?? Venta.TipoCliente ?? "Sin cliente";

    public string Resumen => $"{Venta.Renglones.Count} renglones · {Venta.Kilos.ToString("0.000", CultureInfo.InvariantCulture)} kg · {Venta.Piezas} pza";

    [RelayCommand]
    private void NuevaVenta() => Cerrar(SiguientePaso.NuevaVenta);

    [RelayCommand]
    private void Reimprimir() => Cerrar(SiguientePaso.Reimprimir);

    private static string Mayuscula(string texto) => char.ToUpper(texto[0], CultureInfo.CurrentCulture) + texto[1..];
}

// ============ Corregir renglón (RF-20, RF-23) ============

/// <summary>
/// Corregir la cantidad (RF-23, sin autorización) o el precio a mano (RF-20, con el PIN del dueño) de
/// un renglón en captura. Devuelve el estado de la venta después de los cambios, o null si no cambió nada.
/// </summary>
public sealed partial class EditarRenglonDialogViewModel : DialogoViewModel<EstadoVentaDto>
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    private readonly IEjecutorServicios _ejecutor;
    private readonly IDialogoService _dialogos;
    private readonly RenglonCapturaDto _renglon;
    private EstadoVentaDto? _ultimo;

    public EditarRenglonDialogViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos, RenglonCapturaDto renglon)
    {
        _ejecutor = ejecutor;
        _dialogos = dialogos;
        _renglon = renglon;
        CantidadTexto = renglon.Cantidad.Unidad == UnidadVenta.Kilo
            ? renglon.Cantidad.Valor.ToString("0.000", Invariante)
            : renglon.Cantidad.Valor.ToString("0", Invariante);
        PrecioTexto = renglon.PrecioUnitario.Valor.ToString("0.00", Invariante);
    }

    public string Producto => _renglon.Producto;

    public string EtiquetaCantidad => _renglon.Cantidad.Unidad == UnidadVenta.Kilo ? "Cantidad (kg)" : "Cantidad (pza)";

    public string PrecioActual => $"Precio actual: {_renglon.PrecioUnitario} por {(_renglon.Cantidad.Unidad == UnidadVenta.Kilo ? "kg" : "pza")}";

    [ObservableProperty]
    private string _cantidadTexto;

    [ObservableProperty]
    private string _precioTexto;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    private bool _ocupado;

    private bool PuedeGuardar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        if (!decimal.TryParse(CantidadTexto.Trim(), NumberStyles.Number, Invariante, out var cantidad))
        {
            Mensaje = "Escribe la cantidad con punto decimal, por ejemplo 1.250.";
            return;
        }

        if (!LectorDinero.Intentar(PrecioTexto, out var precio))
        {
            Mensaje = "Escribe el precio en pesos, por ejemplo 160.";
            return;
        }

        Ocupado = true;
        try
        {
            var indice = _renglon.Indice;

            // Primero el precio: si no se autoriza, no cambia nada.
            if (precio != _renglon.PrecioUnitario)
            {
                var cambio = await _ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.CambiarPrecioAsync(indice, precio, null));
                if (cambio.EsFalla && cambio.Errores.Any(e => e.Codigo == CodigosVenta.PrecioManualRequiereAutorizacion))
                {
                    var autorizo = await _dialogos.MostrarAsync(new AutorizacionDialogViewModel(
                        _ejecutor,
                        cambio.MensajeError,
                        AccionBitacora.PrecioManual,
                        $"{_renglon.Producto}: {_renglon.PrecioUnitario} a {precio}",
                        [("Producto", _renglon.Producto), ("Precio nuevo", precio.ToString())]));
                    if (autorizo is null)
                    {
                        Mensaje = "El precio no cambió: no se autorizó.";
                        return;
                    }

                    var duenoId = autorizo.DuenoId;
                    cambio = await _ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.CambiarPrecioAsync(indice, precio, duenoId));
                }

                if (cambio.EsFalla)
                {
                    Mensaje = cambio.MensajeError;
                    return;
                }

                _ultimo = cambio.Valor;
            }

            if (cantidad != _renglon.Cantidad.Valor)
            {
                var cambio = await _ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.CambiarCantidadAsync(indice, cantidad));
                if (cambio.EsFalla)
                {
                    Mensaje = cambio.MensajeError;
                    return;
                }

                _ultimo = cambio.Valor;
            }

            Cerrar(_ultimo);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo corregir el renglón. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Volver() => Cerrar(_ultimo);
}

// ============ F9 Tickets del turno (D-55) ============

public sealed class TicketFilaViewModel(TicketTurnoDto ticket)
{
    public TicketTurnoDto Ticket { get; } = ticket;

    public string Folio => Ticket.Folio.ToString();

    public string Hora => Ticket.HoraLocal.ToString("HH:mm", CultureInfo.InvariantCulture);

    public string Cliente => Ticket.Cliente;

    public string Forma => VentaService.Texto(Ticket.FormaPago);

    public string Total => Ticket.Total.ToString();

    public bool Cancelada => Ticket.Estado == EstadoVenta.Cancelada;

    public string Estado => Cancelada ? "✕ Cancelada" : "✓ Cobrada";
}

/// <summary>
/// F9 (D-55): tickets del turno. Enter reimprime el marcado (P-09); "Cancelar venta cobrada" pide
/// motivo y el PIN del dueño (RN-06, RF-24).
/// </summary>
public sealed partial class TicketsTurnoDialogViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos)
    : DialogoViewModel<bool>, ICargable
{
    public System.Collections.ObjectModel.ObservableCollection<TicketFilaViewModel> Tickets { get; } = [];

    [ObservableProperty]
    private TicketFilaViewModel? _seleccionado;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    private string? _aviso;

    /// <summary>Si se canceló alguna venta (la pantalla de Ventas actualiza su barra).</summary>
    private bool _huboCambios;

    public async Task CargarAsync()
    {
        try
        {
            var lista = await ejecutor.EjecutarAsync<VentaService, IReadOnlyList<TicketTurnoDto>>(v => v.TicketsDelTurnoAsync());
            var marcado = Seleccionado?.Ticket.VentaId;
            Tickets.Clear();
            foreach (var ticket in lista)
            {
                Tickets.Add(new TicketFilaViewModel(ticket));
            }

            Seleccionado = Tickets.FirstOrDefault(t => t.Ticket.VentaId == marcado) ?? Tickets.FirstOrDefault();
            if (Tickets.Count == 0)
            {
                Aviso = "Todavía no hay ventas cobradas en tu turno.";
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudieron leer los tickets. ({error.Message})";
        }
    }

    [RelayCommand]
    private async Task ReimprimirAsync()
    {
        if (Seleccionado is not { } fila)
        {
            return;
        }

        var id = fila.Ticket.VentaId;
        var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado>(v => v.ReimprimirAsync(id));
        Mensaje = resultado.EsFalla ? resultado.MensajeError : null;
        Aviso = resultado.EsFalla ? null : $"Ticket {fila.Folio} enviado a la impresora.";
    }

    [RelayCommand]
    private async Task CancelarVentaAsync()
    {
        if (Seleccionado is not { } fila)
        {
            return;
        }

        Mensaje = null;
        Aviso = null;
        var id = fila.Ticket.VentaId;
        var verificacion = await ejecutor.EjecutarAsync<VentaService, Resultado>(v => v.VerificarCancelacionAsync(id));
        if (verificacion.EsFalla)
        {
            Mensaje = verificacion.MensajeError;
            return;
        }

        var motivo = await dialogos.MostrarAsync(new MotivoCancelacionDialogViewModel(fila));
        if (motivo is null)
        {
            return;
        }

        var autorizo = await dialogos.MostrarAsync(new AutorizacionDialogViewModel(
            ejecutor,
            $"Cancelar la venta cobrada {fila.Folio} por {fila.Total}.",
            AccionBitacora.VentaCancelada,
            $"{fila.Folio}, {fila.Total}. Motivo: {motivo}",
            [("Venta", $"{fila.Folio} · {fila.Cliente}"), ("Total", fila.Total), ("Motivo", motivo)]));
        if (autorizo is null)
        {
            Mensaje = $"La venta {fila.Folio} sigue cobrada: no se autorizó cancelarla.";
            return;
        }

        var duenoId = autorizo.DuenoId;
        var cancelada = await ejecutor.EjecutarAsync<VentaService, Resultado>(v => v.CancelarVentaCobradaAsync(id, motivo, duenoId));
        if (cancelada.EsFalla)
        {
            Mensaje = cancelada.MensajeError;
            return;
        }

        _huboCambios = true;
        await CargarAsync();
        Aviso = $"Venta {fila.Folio} cancelada. Queda guardada como cancelada, con su motivo.";
    }

    [RelayCommand]
    private void Volver() => Cerrar(_huboCambios);
}

/// <summary>Motivo para cancelar una venta cobrada (RF-24). El PIN se pide después.</summary>
public sealed partial class MotivoCancelacionDialogViewModel(TicketFilaViewModel ticket) : DialogoViewModel<string>
{
    public string Titulo => $"Cancelar la venta {ticket.Folio}";

    public string Detalle => $"{ticket.Cliente} · {ticket.Total} · {ticket.Forma} · {ticket.Hora}";

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private void Continuar()
    {
        if (string.IsNullOrWhiteSpace(Motivo))
        {
            Mensaje = "Escribe por qué se cancela la venta.";
            return;
        }

        Cerrar(Motivo.Trim());
    }

    [RelayCommand]
    private void Volver() => Cerrar(null);
}

// ============ 07c Cancelar pedido ============

/// <summary>Pantalla 07c (RF-31): el motivo es obligatorio; "Otro" pide escribirlo.</summary>
public sealed partial class CancelarPedidoDialogViewModel : DialogoViewModel<bool>
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");
    private readonly IEjecutorServicios _ejecutor;

    public CancelarPedidoDialogViewModel(IEjecutorServicios ejecutor, PedidoResumenDto pedido)
    {
        _ejecutor = ejecutor;
        Pedido = pedido;
        Motivos[0].Seleccionado = true;
    }

    public PedidoResumenDto Pedido { get; }

    public string Titulo => $"Cancelar pedido {Pedido.Folio}";

    public string Entrega => PedidoFilaViewModel.TextoEntrega(Pedido.EntregaLocal, DateTime.Now);

    public string Aviso => $"El pedido pasa a Cancelado y sale de la lista de Inicio. Queda en la bitácora con tu nombre, la hora y el motivo. El folio {Pedido.Folio} no se vuelve a usar.";

    public IReadOnlyList<OpcionViewModel> Motivos { get; } =
    [
        new("El cliente ya no lo quiere", "El cliente ya no lo quiere"),
        new("Error de captura", "Error de captura"),
        new("Otro", null),
    ];

    [ObservableProperty]
    private string _detalle = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private void ElegirMotivo(OpcionViewModel motivo) => OpcionViewModel.Elegir(Motivos, motivo);

    [RelayCommand]
    private async Task CancelarPedidoAsync()
    {
        var elegido = (string?)Motivos.Single(m => m.Seleccionado).Valor;
        var detalle = Detalle.Trim();
        if (elegido is null && detalle.Length == 0)
        {
            Mensaje = "Escribe por qué se cancela.";
            return;
        }

        var motivo = elegido is null ? detalle : detalle.Length == 0 ? elegido : $"{elegido}: {detalle}";
        var id = Pedido.Id;
        var cancelado = await _ejecutor.EjecutarAsync<PedidoService, Resultado>(p => p.CancelarAsync(id, motivo));
        if (cancelado.EsFalla)
        {
            Mensaje = cancelado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Volver() => Cerrar(false);
}

// ============ Ver pedido (03e Ventas · surtiendo pedido) ============

public sealed partial class VerPedidoDialogViewModel(PedidoResumenDto pedido) : DialogoViewModel<bool>
{
    public PedidoResumenDto Pedido { get; } = pedido;

    public string Titulo => $"Pedido {Pedido.Folio}";

    public string Entrega => PedidoFilaViewModel.TextoEntrega(Pedido.EntregaLocal, DateTime.Now);

    [RelayCommand]
    private void Cerrar() => Cerrar(true);
}


// ============ 03f La impresora no responde (RF-29, P-09) ============

/// <summary>La venta ya quedó guardada; solo faltó el ticket. Se puede reintentar o seguir sin ticket.</summary>
public sealed partial class ErrorImpresoraDialogViewModel(IEjecutorServicios ejecutor, CobroDto cobro) : DialogoViewModel<bool>
{
    public string Titulo => $"La venta {cobro.Folio} sí quedó guardada";

    public string Resumen => cobro.FormaPago == FormaPago.Efectivo
        ? $"{cobro.Total} · efectivo · cambio {cobro.Cambio}"
        : $"{cobro.Total} · {VentaService.Texto(cobro.FormaPago)}";

    [ObservableProperty]
    private string? _mensaje = cobro.AvisoImpresion;

    [RelayCommand]
    private async Task ReintentarAsync()
    {
        var impreso = await ejecutor.EjecutarAsync<VentaService, Resultado>(v => v.ReimprimirUltimaAsync());
        if (impreso.EsFalla)
        {
            Mensaje = $"Sigue sin imprimir: {impreso.MensajeError}";
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void SeguirSinTicket() => Cerrar(false);
}
