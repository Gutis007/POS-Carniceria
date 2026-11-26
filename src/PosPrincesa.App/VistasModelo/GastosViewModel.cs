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

public sealed class GastoHoyViewModel(GastoHoyDto gasto)
{
    public string Hora => gasto.HoraLocal.ToString("HH:mm", CultureInfo.InvariantCulture);

    public string Categoria => gasto.Categoria;

    public string Detalle => gasto.Detalle;

    public string Monto => gasto.Monto.ToString();
}

/// <summary>Gasto recurrente en "Próximos": la etiqueta siempre con texto además del color (RF-46).</summary>
public sealed class RecurrenteViewModel(RecurrenteDto recurrente)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public RecurrenteDto Recurrente { get; } = recurrente;

    public string Nombre => Recurrente.Nombre;

    public string Fecha
    {
        get
        {
            var texto = Recurrente.ProximoPago.ToString("dddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
            return char.ToUpper(texto[0], Espanol) + texto[1..];
        }
    }

    public string Monto => Recurrente.Aproximado ? $"{Recurrente.Monto} aprox." : Recurrente.Monto.ToString();

    public string Cuando => Recurrente.DiasParaPago switch
    {
        < -1 => $"Hace {-Recurrente.DiasParaPago} días",
        -1 => "Ayer",
        0 => "Hoy",
        1 => "Mañana",
        _ => $"En {Recurrente.DiasParaPago} días",
    };

    public bool EnAviso => Recurrente.EnAviso;

    public bool Vencido => Recurrente.DiasParaPago < 0;
}

public sealed class MovimientoHoyViewModel(MovimientoHoyDto movimiento)
{
    public string Hora => movimiento.HoraLocal.ToString("HH:mm", CultureInfo.InvariantCulture);

    public string Tipo => movimiento.Tipo == TipoMovimientoEfectivo.RetiroDueno ? "Retiro del dueño" : "Otro ingreso";

    public string Detalle => string.Join(" · ", new[] { movimiento.Motivo, movimiento.Usuario }.Where(t => !string.IsNullOrEmpty(t)));

    public string Monto => movimiento.Tipo == TipoMovimientoEfectivo.RetiroDueno ? $"−{movimiento.Monto}" : $"+{movimiento.Monto}";
}

/// <summary>
/// Pantallas 08 y 08d Gastos (RF-43 a RF-47) y 08b Retiros y otros ingresos (RF-41, RF-42). Lo que el
/// Cajero no puede hacer se ve con "Solo el dueño"; además lo valida GastoService (sección 7).
/// </summary>
public sealed partial class GastosViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos) : ObservableObject, ICargable
{
    public ObservableCollection<OpcionViewModel> Categorias { get; } = [];

    public ObservableCollection<GastoHoyViewModel> GastosHoy { get; } = [];

    public ObservableCollection<RecurrenteViewModel> Recurrentes { get; } = [];

    public ObservableCollection<MovimientoHoyViewModel> Movimientos { get; } = [];

    public IReadOnlyList<OpcionViewModel> Formas { get; } =
    [
        new("Efectivo", FormaPago.Efectivo) { Seleccionado = true },
        new("Tarjeta", FormaPago.Tarjeta),
        new("Transferencia", FormaPago.Transferencia),
    ];

    public IReadOnlyList<OpcionViewModel> TiposMovimiento { get; } =
    [
        new("Retiro del dueño", TipoMovimientoEfectivo.RetiroDueno) { Seleccionado = true },
        new("Otro ingreso", TipoMovimientoEfectivo.OtroIngreso),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnRetiros))]
    private bool _enGastos = true;

    public bool EnRetiros => !EnGastos;

    [ObservableProperty]
    private bool _puedeRecurrentesYRetiros;

    [ObservableProperty]
    private string _totalHoy = "$0.00";

    [ObservableProperty]
    private string _efectivoHoy = "$0.00";

    [ObservableProperty]
    private string _quienRegistra = string.Empty;

    [ObservableProperty]
    private string _montoTexto = string.Empty;

    [ObservableProperty]
    private string _proveedor = string.Empty;

    [ObservableProperty]
    private string _comprobante = string.Empty;

    [ObservableProperty]
    private string _nota = string.Empty;

    [ObservableProperty]
    private string _montoMovimientoTexto = string.Empty;

    [ObservableProperty]
    private string _motivoMovimiento = string.Empty;

    [ObservableProperty]
    private string _turnoMovimientos = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    private string? _aviso;

    // Un error nuevo reemplaza al aviso de lo que se guardó antes, para no mostrar los dos a la vez.
    partial void OnMensajeChanged(string? value)
    {
        if (value is not null)
        {
            Aviso = null;
        }
    }

    public async Task CargarAsync()
    {
        try
        {
            var pantalla = await ejecutor.EjecutarAsync<GastoService, GastosPantallaDto>(g => g.PantallaAsync());
            var elegida = Categorias.FirstOrDefault(c => c.Seleccionado)?.Valor;
            Categorias.Clear();
            foreach (var c in pantalla.Categorias)
            {
                Categorias.Add(new OpcionViewModel(c.Nombre, c.Id) { Seleccionado = Equals(c.Id, elegida) });
            }

            if (!Categorias.Any(c => c.Seleccionado) && Categorias.Count > 0)
            {
                Categorias[0].Seleccionado = true;
            }

            GastosHoy.Clear();
            foreach (var g in pantalla.GastosHoy)
            {
                GastosHoy.Add(new GastoHoyViewModel(g));
            }

            Recurrentes.Clear();
            foreach (var r in pantalla.Recurrentes)
            {
                Recurrentes.Add(new RecurrenteViewModel(r));
            }

            TotalHoy = pantalla.TotalHoy.ToString();
            EfectivoHoy = pantalla.EfectivoHoy.ToString();
            PuedeRecurrentesYRetiros = pantalla.PuedeRecurrentesYRetiros;
            QuienRegistra = $"Registra: {pantalla.Usuario}";
            if (EnRetiros)
            {
                await CargarMovimientosAsync();
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudieron leer los gastos. ({error.Message})";
        }
    }

    [RelayCommand]
    private void VerGastos()
    {
        EnGastos = true;
        Mensaje = null;
    }

    [RelayCommand]
    private async Task VerRetirosAsync()
    {
        if (!PuedeRecurrentesYRetiros)
        {
            return;
        }

        EnGastos = false;
        Mensaje = null;
        await CargarMovimientosAsync();
    }

    private async Task CargarMovimientosAsync()
    {
        var hoy = await ejecutor.EjecutarAsync<GastoService, Resultado<MovimientosHoyDto>>(g => g.MovimientosHoyAsync());
        if (hoy.EsFalla)
        {
            Mensaje = hoy.MensajeError;
            return;
        }

        Movimientos.Clear();
        foreach (var m in hoy.Valor.Movimientos)
        {
            Movimientos.Add(new MovimientoHoyViewModel(m));
        }

        TurnoMovimientos = hoy.Valor.Turno is { } turno
            ? $"{turno} · el efectivo esperado ya incluye estos movimientos"
            : "No hay un turno abierto en la caja: abre la caja para registrar movimientos.";
    }

    [RelayCommand]
    private void ElegirCategoria(OpcionViewModel categoria) => OpcionViewModel.Elegir(Categorias, categoria);

    [RelayCommand]
    private void ElegirForma(OpcionViewModel forma) => OpcionViewModel.Elegir(Formas, forma);

    [RelayCommand]
    private void ElegirTipoMovimiento(OpcionViewModel tipo) => OpcionViewModel.Elegir(TiposMovimiento, tipo);

    [RelayCommand]
    private async Task GuardarGastoAsync()
    {
        if (Categorias.FirstOrDefault(c => c.Seleccionado)?.Valor is not int categoriaId)
        {
            Mensaje = "Elige la categoría del gasto.";
            return;
        }

        if (!LectorDinero.Intentar(MontoTexto, out var monto))
        {
            Mensaje = "Escribe el monto en pesos, por ejemplo 950.";
            return;
        }

        var forma = (FormaPago)Formas.Single(f => f.Seleccionado).Valor!;
        var datos = new GastoNuevo(categoriaId, monto, forma, Proveedor, Comprobante, Nota);
        var guardado = await ejecutor.EjecutarAsync<GastoService, Resultado>(g => g.RegistrarAsync(datos));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Mensaje = null;
        Aviso = $"Gasto de {monto} guardado.";
        MontoTexto = Proveedor = Comprobante = Nota = string.Empty;
        await CargarAsync();
    }

    [RelayCommand]
    private async Task NuevoRecurrenteAsync()
    {
        if (!PuedeRecurrentesYRetiros)
        {
            return;
        }

        var categorias = Categorias.Select(c => new CategoriaGastoDto((int)c.Valor!, c.Texto)).ToList();
        if (await dialogos.MostrarAsync(new GastoRecurrenteDialogViewModel(ejecutor, categorias)))
        {
            Aviso = "Gasto recurrente guardado. Aparece en \"Próximos gastos recurrentes\".";
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task EditarCategoriasAsync()
    {
        if (!PuedeRecurrentesYRetiros)
        {
            return;
        }

        var todas = await ejecutor.EjecutarAsync<GastoService, Resultado<IReadOnlyList<CategoriaGastoEdicion>>>(g => g.CategoriasParaEditarAsync());
        if (todas.EsFalla)
        {
            Mensaje = todas.MensajeError;
            return;
        }

        if (await dialogos.MostrarAsync(new CategoriasGastoDialogViewModel(ejecutor, todas.Valor)))
        {
            Aviso = "Categorías de gasto guardadas.";
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task PagarRecurrenteAsync(RecurrenteViewModel recurrente)
    {
        if (!PuedeRecurrentesYRetiros)
        {
            return;
        }

        if (await dialogos.MostrarAsync(new PagarRecurrenteDialogViewModel(ejecutor, recurrente.Recurrente)))
        {
            Aviso = $"Pago de \"{recurrente.Nombre}\" registrado como gasto de hoy.";
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task GuardarMovimientoAsync()
    {
        if (!LectorDinero.Intentar(MontoMovimientoTexto, out var monto))
        {
            Mensaje = "Escribe el monto en pesos, por ejemplo 1000.";
            return;
        }

        var tipo = (TipoMovimientoEfectivo)TiposMovimiento.Single(t => t.Seleccionado).Valor!;
        var motivo = MotivoMovimiento;
        var guardado = await ejecutor.EjecutarAsync<GastoService, Resultado>(g => g.RegistrarMovimientoAsync(tipo, monto, motivo));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Mensaje = null;
        Aviso = tipo == TipoMovimientoEfectivo.RetiroDueno ? $"Retiro de {monto} registrado." : $"Ingreso de {monto} registrado.";
        MontoMovimientoTexto = MotivoMovimiento = string.Empty;
        await CargarMovimientosAsync();
    }
}

// ============ 08c Nuevo gasto recurrente ============

/// <summary>Pantalla 08c (RF-46, D-70): con la vista previa del primer aviso y el primer pago.</summary>
public sealed partial class GastoRecurrenteDialogViewModel : DialogoViewModel<bool>
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");
    private readonly IEjecutorServicios _ejecutor;

    public GastoRecurrenteDialogViewModel(IEjecutorServicios ejecutor, IReadOnlyList<CategoriaGastoDto> categorias)
    {
        _ejecutor = ejecutor;
        Categorias = categorias.Select(c => new OpcionViewModel(c.Nombre, c.Id)).ToList();
        if (Categorias.Count > 0)
        {
            Categorias[0].Seleccionado = true;
        }

        DiasSemana = Enumerable.Range(0, 7)
            .Select(d => (DayOfWeek)((d + 1) % 7)) // Lunes primero.
            .Select(d => new OpcionViewModel(Espanol.DateTimeFormat.GetAbbreviatedDayName(d).TrimEnd('.'), (int)d))
            .ToList();
        DiasSemana[0].Seleccionado = true;
        _ = ActualizarVistaAsync();
    }

    public IReadOnlyList<OpcionViewModel> Categorias { get; }

    public IReadOnlyList<OpcionViewModel> Frecuencias { get; } =
    [
        new("Cada semana", FrecuenciaGasto.Semanal),
        new("Cada quincena", FrecuenciaGasto.Quincenal),
        new("Cada mes", FrecuenciaGasto.Mensual) { Seleccionado = true },
    ];

    public IReadOnlyList<OpcionViewModel> DiasSemana { get; }

    public IReadOnlyList<OpcionViewModel> Avisos { get; } =
    [
        new("El mismo día", 0),
        new("3 días antes", 3) { Seleccionado = true },
    ];

    public IReadOnlyList<OpcionViewModel> Formas { get; } =
    [
        new("Efectivo", FormaPago.Efectivo) { Seleccionado = true },
        new("Transferencia", FormaPago.Transferencia),
    ];

    [ObservableProperty]
    private string _nombre = string.Empty;

    [ObservableProperty]
    private string _montoTexto = string.Empty;

    [ObservableProperty]
    private string _diaMesTexto = "1";

    [ObservableProperty]
    private string _proveedor = string.Empty;

    [ObservableProperty]
    private bool _aproximado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsSemanal), nameof(EsMensual), nameof(EsQuincenal))]
    private FrecuenciaGasto _frecuencia = FrecuenciaGasto.Mensual;

    [ObservableProperty]
    private string _primerAviso = "—";

    [ObservableProperty]
    private string _primerPago = "—";

    [ObservableProperty]
    private string? _mensaje;

    public bool EsSemanal => Frecuencia == FrecuenciaGasto.Semanal;

    public bool EsMensual => Frecuencia == FrecuenciaGasto.Mensual;

    public bool EsQuincenal => Frecuencia == FrecuenciaGasto.Quincenal;

    [RelayCommand]
    private void ElegirCategoria(OpcionViewModel o) => OpcionViewModel.Elegir(Categorias, o);

    [RelayCommand]
    private async Task ElegirFrecuenciaAsync(OpcionViewModel o)
    {
        OpcionViewModel.Elegir(Frecuencias, o);
        Frecuencia = (FrecuenciaGasto)o.Valor!;
        await ActualizarVistaAsync();
    }

    [RelayCommand]
    private async Task ElegirDiaSemanaAsync(OpcionViewModel o)
    {
        OpcionViewModel.Elegir(DiasSemana, o);
        await ActualizarVistaAsync();
    }

    [RelayCommand]
    private async Task ElegirAvisoAsync(OpcionViewModel o)
    {
        OpcionViewModel.Elegir(Avisos, o);
        await ActualizarVistaAsync();
    }

    [RelayCommand]
    private void ElegirForma(OpcionViewModel o) => OpcionViewModel.Elegir(Formas, o);

    partial void OnDiaMesTextoChanged(string value) => _ = ActualizarVistaAsync();

    partial void OnMontoTextoChanged(string value) => _ = ActualizarVistaAsync();

    partial void OnAproximadoChanged(bool value) => _ = ActualizarVistaAsync();

    private int Dia => Frecuencia switch
    {
        FrecuenciaGasto.Semanal => (int)DiasSemana.Single(d => d.Seleccionado).Valor!,
        FrecuenciaGasto.Mensual => int.TryParse(DiaMesTexto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var d) ? d : 0,
        _ => 0,
    };

    private int AvisarDiasAntes => (int)Avisos.Single(a => a.Seleccionado).Valor!;

    private async Task ActualizarVistaAsync()
    {
        if (Frecuencia == FrecuenciaGasto.Mensual && Dia is < 1 or > 31)
        {
            PrimerAviso = PrimerPago = "—";
            return;
        }

        var (frecuencia, dia, aviso) = (Frecuencia, Dia, AvisarDiasAntes);
        var vista = await _ejecutor.EjecutarAsync<GastoService, VistaRecurrenteDto>(g => Task.FromResult(g.VistaRecurrente(frecuencia, dia, aviso)));
        PrimerAviso = Fecha(vista.PrimerAviso);
        var monto = LectorDinero.Intentar(MontoTexto, out var m) && m.EsPositivo ? $" · {m}{(Aproximado ? " aprox." : string.Empty)}" : string.Empty;
        PrimerPago = Fecha(vista.PrimerPago) + monto;
    }

    private static string Fecha(DateOnly fecha) => fecha.ToString("dddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (!LectorDinero.Intentar(MontoTexto, out var monto))
        {
            Mensaje = "Escribe el monto en pesos, por ejemplo 450.";
            return;
        }

        var datos = new RecurrenteNuevo(
            Nombre, (int)Categorias.Single(c => c.Seleccionado).Valor!, monto, Aproximado, Frecuencia, Dia, AvisarDiasAntes,
            (FormaPago)Formas.Single(f => f.Seleccionado).Valor!, Proveedor);
        var guardado = await _ejecutor.EjecutarAsync<GastoService, Resultado>(g => g.CrearRecurrenteAsync(datos));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ Pagar gasto recurrente (P-05) ============

/// <summary>P-05: el gasto recurrente se confirma al pagarlo, con el monto real.</summary>
public sealed partial class PagarRecurrenteDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;

    public PagarRecurrenteDialogViewModel(IEjecutorServicios ejecutor, RecurrenteDto recurrente)
    {
        _ejecutor = ejecutor;
        Recurrente = recurrente;
        MontoTexto = recurrente.Monto.Valor.ToString("0.00", CultureInfo.InvariantCulture);
        Formas =
        [
            new("Efectivo", FormaPago.Efectivo),
            new("Tarjeta", FormaPago.Tarjeta),
            new("Transferencia", FormaPago.Transferencia),
        ];
        (Formas.FirstOrDefault(f => (FormaPago)f.Valor! == recurrente.FormaPagoHabitual) ?? Formas[0]).Seleccionado = true;
    }

    public RecurrenteDto Recurrente { get; }

    public string Titulo => $"Pagar: {Recurrente.Nombre}";

    public string Detalle => Recurrente.Aproximado
        ? $"Monto aproximado: {Recurrente.Monto}. Escribe lo que se pagó de verdad."
        : $"Monto de siempre: {Recurrente.Monto}. Cámbialo si esta vez fue distinto.";

    public IReadOnlyList<OpcionViewModel> Formas { get; }

    [ObservableProperty]
    private string _montoTexto;

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private void ElegirForma(OpcionViewModel o) => OpcionViewModel.Elegir(Formas, o);

    [RelayCommand]
    private async Task PagarAsync()
    {
        if (!LectorDinero.Intentar(MontoTexto, out var monto))
        {
            Mensaje = "Escribe el monto en pesos, por ejemplo 1200.";
            return;
        }

        var forma = (FormaPago)Formas.Single(f => f.Seleccionado).Valor!;
        var id = Recurrente.Id;
        var pagado = await _ejecutor.EjecutarAsync<GastoService, Resultado>(g => g.PagarRecurrenteAsync(id, monto, forma));
        if (pagado.EsFalla)
        {
            Mensaje = pagado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ Editar categorías de gasto (RF-44, D-75) ============

public sealed partial class CategoriaEditableViewModel(int id, string nombre, bool activa) : ObservableObject
{
    public int Id { get; } = id;

    public bool EsNueva => Id == 0;

    [ObservableProperty]
    private string _nombre = nombre;

    [ObservableProperty]
    private bool _activa = activa;
}

/// <summary>D-75: solo el Dueño. Se agregan, se renombran y se desactivan; no se borran.</summary>
public sealed partial class CategoriasGastoDialogViewModel(IEjecutorServicios ejecutor, IReadOnlyList<CategoriaGastoEdicion> categorias)
    : DialogoViewModel<bool>
{
    public ObservableCollection<CategoriaEditableViewModel> Categorias { get; } =
        new(categorias.Select(c => new CategoriaEditableViewModel(c.Id, c.Nombre, c.Activa)));

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private void Agregar() => Categorias.Add(new CategoriaEditableViewModel(0, string.Empty, true));

    // Solo las que se acaban de agregar; las guardadas se desactivan (D-75).
    [RelayCommand]
    private void Quitar(CategoriaEditableViewModel categoria)
    {
        if (categoria.EsNueva)
        {
            Categorias.Remove(categoria);
        }
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var datos = Categorias.Select(c => new CategoriaGastoEdicion(c.Id, c.Nombre, c.Activa)).ToList();
        var guardado = await ejecutor.EjecutarAsync<GastoService, Resultado>(g => g.GuardarCategoriasAsync(datos));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}
