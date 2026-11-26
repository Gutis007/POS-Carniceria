using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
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

/// <summary>Barra horizontal: el largo ya viene calculado por ReportesService.</summary>
public sealed class BarraViewModel(BarraDto barra)
{
    public string Nombre => barra.Nombre;

    public string Monto => barra.Monto.ToString();

    public string Detalle => barra.Detalle;

    public double Proporcion => (double)barra.Proporcion;

    // Largo de la barra como proporción de estrellas de una cuadrícula (lo lleno y lo vacío).
    public GridLength Lleno => new((double)barra.Proporcion, GridUnitType.Star);

    public GridLength Vacio => new(1 - (double)barra.Proporcion, GridUnitType.Star);
}

/// <summary>Columna de la gráfica de ingresos y egresos (RF-57).</summary>
public sealed class DiaViewModel(DiaGraficaDto dia, bool corto)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public string Etiqueta
    {
        get
        {
            // En un mes solo se rotulan el 1 y cada 5 días, para que quepan.
            if (corto)
            {
                return dia.Dia.Day == 1 || dia.Dia.Day % 5 == 0 || dia.EsMejorDia ? dia.Dia.Day.ToString(CultureInfo.InvariantCulture) : string.Empty;
            }

            var texto = dia.Dia.ToString("ddd", Espanol).TrimEnd('.');
            return char.ToUpper(texto[0], Espanol) + texto[1..];
        }
    }

    public string Ingresos => corto ? string.Empty : dia.Ingresos.ToString();

    public string Descripcion => $"{dia.Dia.ToString("dddd d MMM", Espanol)}: ingresos {dia.Ingresos}, egresos {dia.Egresos}";

    public GridLength AltoIngresos => new((double)dia.ProporcionIngresos, GridUnitType.Star);

    public GridLength VacioIngresos => new(1 - (double)dia.ProporcionIngresos, GridUnitType.Star);

    public GridLength AltoEgresos => new((double)dia.ProporcionEgresos, GridUnitType.Star);

    public GridLength VacioEgresos => new(1 - (double)dia.ProporcionEgresos, GridUnitType.Star);

    public bool EsMejorDia => dia.EsMejorDia;
}

/// <summary>Saldo de un cliente: estado siempre con texto además del color (sección 9).</summary>
public sealed class SaldoClienteViewModel(SaldoClienteDto saldo, DateOnly hoy)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public string Nombre => saldo.Nombre;

    public string Tickets => saldo.Tickets.ToString(CultureInfo.InvariantCulture);

    public string Saldo => saldo.Saldo.ToString();

    public string Vencido => saldo.Vencido.ToString();

    public bool HayVencido => saldo.Vencido.EsPositivo;

    public string Atraso => saldo.DiasAtraso switch
    {
        0 => "—",
        1 => "1 día",
        var d => $"{d} días",
    };

    public EstadoCuenta Estado => saldo.Estado;

    public string TextoEstado => saldo.Estado switch
    {
        EstadoCuenta.Vencida => "Vencida",
        EstadoCuenta.PorVencer => "Por vencer",
        _ => "✓ Al corriente",
    };

    public string Detalle
    {
        get
        {
            var faltan = saldo.ProximoVencimiento.DayNumber - hoy.DayNumber;
            return saldo.Estado switch
            {
                EstadoCuenta.Vencida => saldo.DiasAtraso == 1 ? "1 día de atraso" : $"{saldo.DiasAtraso} días de atraso",
                _ when faltan == 0 => "Vence hoy",
                _ when faltan == 1 => "Vence mañana",
                EstadoCuenta.PorVencer => $"Vence en {faltan} días",
                _ => $"Vence el {saldo.ProximoVencimiento.ToString("d MMM", Espanol).TrimEnd('.')}",
            };
        }
    }
}

public sealed class FilaGastoViewModel(GastoGrandeDto gasto)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public string Fecha => gasto.FechaLocal.ToString("d MMM", Espanol).TrimEnd('.');

    public string Concepto => gasto.Concepto;

    public string Monto => gasto.Monto.ToString();
}

public sealed class FilaDescuentoViewModel(DescuentoDto descuento)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public string Fecha => descuento.FechaLocal.ToString("d MMM", Espanol).TrimEnd('.');

    public string Folio => descuento.Folio.ToString();

    public string Cliente => descuento.Cliente;

    public string Cajero => descuento.Cajero;

    public string Descuento => $"{descuento.Porcentaje.ToString("0.#", CultureInfo.InvariantCulture)} % · {descuento.Monto}";

    public string Motivo => string.IsNullOrWhiteSpace(descuento.Motivo) ? "—" : descuento.Motivo;

    public string Autorizo => descuento.Autorizo ?? "—";

    public bool SobreLimite => descuento.SobreLimite;
}

public sealed class FilaCorteViewModel(CorteReporteDto corte)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public string Fecha
    {
        get
        {
            var texto = corte.AperturaLocal.ToString("ddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
            return char.ToUpper(texto[0], Espanol) + texto[1..];
        }
    }

    // D-82: el turno se muestra con su hora de apertura y de cierre.
    public string Turno => $"{corte.AperturaLocal:HH:mm} a {corte.CierreLocal:HH:mm}";

    public string Cajero => corte.Cajero;

    public string Esperado => corte.Esperado.ToString();

    public string Contado => corte.Contado.ToString();

    public string Diferencia => corte.Diferencia switch
    {
        { EsCero: true } => $"✓ {corte.Diferencia}",
        { EsNegativo: true } => $"Faltan {-corte.Diferencia}",
        _ => $"Sobran {corte.Diferencia}",
    };

    public bool Faltante => corte.Diferencia.EsNegativo;

    public string Motivo => string.IsNullOrWhiteSpace(corte.Motivo) ? "—" : corte.Motivo;
}

/// <summary>
/// Pantallas 04 a 04e Reportes (RF-54 a RF-63). Solo el Dueño; también lo valida ReportesService.
/// Todas las cifras y los largos de las barras los calcula el servicio.
/// </summary>
public sealed partial class ReportesViewModel(IEjecutorServicios ejecutor) : ObservableObject, ICargable
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");
    private PeriodoReporte? _periodo;
    private DateOnly _hoy;
    private ReporteVentasDto? _ventas;

    public IReadOnlyList<OpcionViewModel> Pestanas { get; } =
    [
        new("Ventas", PestanaReporte.Ventas) { Seleccionado = true },
        new("Gastos", PestanaReporte.Gastos),
        new("Cuentas por cobrar", PestanaReporte.Cuentas),
        new("Descuentos", PestanaReporte.Descuentos),
        new("Cortes de caja", PestanaReporte.Cortes),
    ];

    public IReadOnlyList<OpcionViewModel> Tipos { get; } =
    [
        new("Día", TipoPeriodo.Dia),
        new("Semana", TipoPeriodo.Semana) { Seleccionado = true },
        new("Mes", TipoPeriodo.Mes),
        new("Rango", TipoPeriodo.Rango),
    ];

    public IReadOnlyList<OpcionViewModel> Desgloses { get; } = Enum.GetValues<TipoDesglose>()
        .Select(t => new OpcionViewModel(ReportesService.NombreDesglose(t), t) { Seleccionado = t == TipoDesglose.Producto })
        .ToList();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnVentas), nameof(EnGastos), nameof(EnCuentas), nameof(EnDescuentos), nameof(EnCortes))]
    private PestanaReporte _pestana = PestanaReporte.Ventas;

    public bool EnVentas => Pestana == PestanaReporte.Ventas;

    public bool EnGastos => Pestana == PestanaReporte.Gastos;

    public bool EnCuentas => Pestana == PestanaReporte.Cuentas;

    public bool EnDescuentos => Pestana == PestanaReporte.Descuentos;

    public bool EnCortes => Pestana == PestanaReporte.Cortes;

    [ObservableProperty]
    private string _textoPeriodo = string.Empty;

    [ObservableProperty]
    private bool _esRango;

    [ObservableProperty]
    private DateTime? _desde;

    [ObservableProperty]
    private DateTime? _hasta;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    private string? _aviso;

    /// <summary>Lo pide la vista: el cuadro "Guardar como" de Windows.</summary>
    public Func<string, string?>? PedirRuta { get; set; }

    // ============ Ventas ============
    [ObservableProperty] private string _ingresos = string.Empty;
    [ObservableProperty] private string _egresos = string.Empty;
    [ObservableProperty] private string _saldo = string.Empty;
    [ObservableProperty] private string _tituloSaldo = string.Empty;
    [ObservableProperty] private string _comparacion = string.Empty;
    [ObservableProperty] private string _tituloCorte = "Último corte de caja";
    [ObservableProperty] private string _resultadoCorte = "Sin cortes";
    [ObservableProperty] private string _montoCorte = string.Empty;
    [ObservableProperty] private bool _corteConDiferencia;
    [ObservableProperty] private string _resumenDias = string.Empty;
    [ObservableProperty] private GridLength _arribaPromedio = new(1, GridUnitType.Star);
    [ObservableProperty] private GridLength _abajoPromedio = new(0, GridUnitType.Star);
    [ObservableProperty] private bool _hayPromedio;
    [ObservableProperty] private string _tituloDesglose = "Ventas por producto";

    public string LeyendaUtilidad => CalculadoraIngresos.LeyendaUtilidad;

    public ObservableCollection<DiaViewModel> Dias { get; } = [];

    public ObservableCollection<AlertaDto> Alertas { get; } = [];

    public ObservableCollection<SaldoClienteViewModel> CuentasVentas { get; } = [];

    public ObservableCollection<BarraViewModel> Desglose { get; } = [];

    // ============ Gastos ============
    [ObservableProperty] private string _gastosTotal = string.Empty;
    [ObservableProperty] private string _gastosEfectivo = string.Empty;
    [ObservableProperty] private string _gastosOtros = string.Empty;
    [ObservableProperty] private string _retiros = string.Empty;
    [ObservableProperty] private string _tituloGastos = string.Empty;
    [ObservableProperty] private string? _proximoRecurrente;

    public ObservableCollection<BarraViewModel> GastosPorCategoria { get; } = [];

    public ObservableCollection<FilaGastoViewModel> GastosGrandes { get; } = [];

    // ============ Cuentas ============
    [ObservableProperty] private string _cuentasTotal = string.Empty;
    [ObservableProperty] private string _cuentasVencido = string.Empty;
    [ObservableProperty] private string _cuentasClientesVencidos = string.Empty;
    [ObservableProperty] private string _tituloPorVencer = string.Empty;
    [ObservableProperty] private string _cuentasPorVencer = string.Empty;
    [ObservableProperty] private string _cuentasTicketsPorVencer = string.Empty;
    [ObservableProperty] private string _tituloCobrado = string.Empty;
    [ObservableProperty] private string _cuentasCobrado = string.Empty;
    [ObservableProperty] private string _cuentasAbonos = string.Empty;
    [ObservableProperty] private string _cuentasTicketsTotal = string.Empty;

    public ObservableCollection<SaldoClienteViewModel> SaldosClientes { get; } = [];

    public ObservableCollection<BarraViewModel> Antiguedad { get; } = [];

    // ============ Descuentos ============
    [ObservableProperty] private string _descuentosTotal = string.Empty;
    [ObservableProperty] private string _tituloDescuentos = string.Empty;
    [ObservableProperty] private string _descuentosVentas = string.Empty;
    [ObservableProperty] private string _tituloSobreLimite = string.Empty;
    [ObservableProperty] private string _descuentosSobreLimite = string.Empty;
    [ObservableProperty] private string _descuentosRechazados = string.Empty;

    public ObservableCollection<FilaDescuentoViewModel> Descuentos { get; } = [];

    public ObservableCollection<BarraViewModel> DescuentosPorCajero { get; } = [];

    // ============ Cortes ============
    [ObservableProperty] private string _tituloCortes = string.Empty;
    [ObservableProperty] private string _cortesTotal = string.Empty;
    [ObservableProperty] private string _cortesCuadraron = string.Empty;
    [ObservableProperty] private string _cortesFaltantes = string.Empty;
    [ObservableProperty] private string _cortesSobrantes = string.Empty;

    public ObservableCollection<FilaCorteViewModel> Cortes { get; } = [];

    public async Task CargarAsync()
    {
        _hoy = await ejecutor.EjecutarAsync<ReportesService, DateOnly>(r => Task.FromResult(r.Hoy()));
        _periodo ??= await ejecutor.EjecutarAsync<ReportesService, PeriodoReporte>(r => Task.FromResult(r.PeriodoInicial()));
        await RecargarAsync();
    }

    private string NombrePeriodo => _periodo?.Tipo switch
    {
        TipoPeriodo.Dia => "del día",
        TipoPeriodo.Semana => "de la semana",
        TipoPeriodo.Mes => "del mes",
        _ => "del periodo",
    };

    private string EnPeriodo => _periodo?.Tipo switch
    {
        TipoPeriodo.Dia => "este día",
        TipoPeriodo.Semana => "esta semana",
        TipoPeriodo.Mes => "este mes",
        _ => "el periodo",
    };

    private async Task RecargarAsync()
    {
        if (_periodo is not { } periodo)
        {
            return;
        }

        TextoPeriodo = ReportesService.TextoPeriodo(periodo);
        EsRango = periodo.Tipo == TipoPeriodo.Rango;
        Mensaje = null;
        try
        {
            switch (Pestana)
            {
                case PestanaReporte.Ventas:
                    Mostrar(await ejecutor.EjecutarAsync<ReportesService, Resultado<ReporteVentasDto>>(r => r.VentasAsync(periodo)), MostrarVentas);
                    break;
                case PestanaReporte.Gastos:
                    Mostrar(await ejecutor.EjecutarAsync<ReportesService, Resultado<ReporteGastosDto>>(r => r.GastosAsync(periodo)), MostrarGastos);
                    break;
                case PestanaReporte.Cuentas:
                    Mostrar(await ejecutor.EjecutarAsync<ReportesService, Resultado<ReporteCuentasDto>>(r => r.CuentasAsync(periodo)), MostrarCuentas);
                    break;
                case PestanaReporte.Descuentos:
                    Mostrar(await ejecutor.EjecutarAsync<ReportesService, Resultado<ReporteDescuentosDto>>(r => r.DescuentosAsync(periodo)), MostrarDescuentos);
                    break;
                default:
                    Mostrar(await ejecutor.EjecutarAsync<ReportesService, Resultado<ReporteCortesDto>>(r => r.CortesAsync(periodo)), MostrarCortes);
                    break;
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo armar el reporte. ({error.Message})";
        }
    }

    private void Mostrar<T>(Resultado<T> resultado, Action<T> mostrar)
    {
        if (resultado.EsFalla)
        {
            Mensaje = resultado.MensajeError;
            return;
        }

        mostrar(resultado.Valor);
    }

    private void MostrarVentas(ReporteVentasDto r)
    {
        _ventas = r;
        Ingresos = $"+{r.Ingresos}";
        Egresos = r.Egresos.EsCero ? r.Egresos.ToString() : $"−{r.Egresos}";
        Saldo = r.Saldo.ToString();
        TituloSaldo = $"Saldo {NombrePeriodo}";
        Comparacion = r.CambioIngresos is { } cambio
            ? $"Periodo anterior: {r.IngresosPeriodoAnterior} ({(cambio >= 0 ? "+" : "−")}{Math.Abs(cambio)} %)"
            : $"Periodo anterior: {r.IngresosPeriodoAnterior}";

        if (r.UltimoCorte is { } corte)
        {
            TituloCorte = $"Último corte: {corte.Cajero}, {corte.CierreLocal.ToString("ddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal)}";
            ResultadoCorte = corte.Diferencia.EsCero ? "✓ Cuadró" : corte.Diferencia.EsNegativo ? "Faltaron" : "Sobraron";
            MontoCorte = corte.Diferencia.EsNegativo ? (-corte.Diferencia).ToString() : corte.Diferencia.ToString();
            CorteConDiferencia = !corte.Diferencia.EsCero;
        }
        else
        {
            TituloCorte = "Último corte de caja";
            ResultadoCorte = "Sin cortes";
            MontoCorte = string.Empty;
            CorteConDiferencia = false;
        }

        var corto = r.Dias.Count > 7;
        Reemplazar(Dias, r.Dias.Select(d => new DiaViewModel(d, corto)));
        var promedio = (double)r.ProporcionPromedio;
        HayPromedio = promedio > 0;
        ArribaPromedio = new GridLength(1 - promedio, GridUnitType.Star);
        AbajoPromedio = new GridLength(promedio, GridUnitType.Star);
        ResumenDias = r.MejorDia is { } mejor
            ? $"Promedio por día: {r.PromedioIngresos} · Mejor día: {Dia(mejor.Dia)} ({mejor.Ingresos})"
                + (r.PeorDia is { } peor ? $" · Día más flojo: {Dia(peor.Dia)} ({peor.Ingresos})" : string.Empty)
            : "Sin ingresos en este periodo.";

        Reemplazar(Alertas, r.Alertas);
        Reemplazar(CuentasVentas, r.Cuentas.Select(c => new SaldoClienteViewModel(c, _hoy)));
        MostrarDesglose();
    }

    private static string Dia(DateOnly dia) => dia.ToString("ddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);

    private void MostrarDesglose()
    {
        if (_ventas is null)
        {
            return;
        }

        var tipo = (TipoDesglose)Desgloses.Single(d => d.Seleccionado).Valor!;
        TituloDesglose = $"Ventas por {ReportesService.NombreDesglose(tipo).ToLower(Espanol)}";
        Reemplazar(Desglose, _ventas.Desgloses[tipo].Select(b => new BarraViewModel(b)));
    }

    private void MostrarGastos(ReporteGastosDto g)
    {
        TituloGastos = $"Gastos {NombrePeriodo}";
        GastosTotal = g.Total.EsCero ? g.Total.ToString() : $"−{g.Total}";
        GastosEfectivo = g.Efectivo.ToString();
        GastosOtros = g.TransferenciaOTarjeta.ToString();
        Retiros = g.Retiros.ToString();
        Reemplazar(GastosPorCategoria, g.PorCategoria.Select(b => new BarraViewModel(b)));
        Reemplazar(GastosGrandes, g.MasGrandes.Select(x => new FilaGastoViewModel(x)));
        ProximoRecurrente = g.ProximoRecurrente is { } r
            ? $"Próximo recurrente: {r.Nombre} · {r.ProximoPago.ToString("dddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal)} · {r.Monto}{(r.Aproximado ? " aprox." : string.Empty)}"
            : null;
    }

    private void MostrarCuentas(ReporteCuentasDto c)
    {
        TextoPeriodo = $"Saldos al {c.Hoy.ToString("dddd d MMM yyyy", Espanol).Replace(".", string.Empty, StringComparison.Ordinal)}";
        CuentasTotal = c.Total.ToString();
        CuentasVencido = c.Vencido.ToString();
        CuentasClientesVencidos = c.ClientesVencidos == 1 ? "1 cliente" : $"{c.ClientesVencidos} clientes";
        TituloPorVencer = $"Por vencer ({c.UmbralPorVencer} días)";
        CuentasPorVencer = c.PorVencer.ToString();
        CuentasTicketsPorVencer = c.TicketsPorVencer == 1 ? "1 ticket" : $"{c.TicketsPorVencer} tickets";
        TituloCobrado = $"Cobrado {EnPeriodo}";
        CuentasCobrado = c.Cobrado.ToString();
        CuentasAbonos = c.Abonos == 1 ? "1 abono" : $"{c.Abonos} abonos";
        CuentasTicketsTotal = c.Clientes.Sum(s => s.Tickets).ToString(CultureInfo.InvariantCulture);
        Reemplazar(SaldosClientes, c.Clientes.Select(s => new SaldoClienteViewModel(s, c.Hoy)));
        Reemplazar(Antiguedad, c.Antiguedad.Select(b => new BarraViewModel(b)));
    }

    private void MostrarDescuentos(ReporteDescuentosDto d)
    {
        TituloDescuentos = $"Descuentos {NombrePeriodo}";
        DescuentosTotal = d.Total.ToString();
        DescuentosVentas = d.Ventas.ToString(CultureInfo.InvariantCulture);
        TituloSobreLimite = $"Sobre el límite de {d.Limite.Valor.ToString("0.##", CultureInfo.InvariantCulture)} %";
        DescuentosSobreLimite = d.SobreLimite.ToString(CultureInfo.InvariantCulture);
        DescuentosRechazados = d.Rechazados.ToString(CultureInfo.InvariantCulture);
        Reemplazar(Descuentos, d.Descuentos.Select(x => new FilaDescuentoViewModel(x)));
        Reemplazar(DescuentosPorCajero, d.PorCajero.Select(b => new BarraViewModel(b)));
    }

    private void MostrarCortes(ReporteCortesDto c)
    {
        TituloCortes = $"Cortes {NombrePeriodo}";
        CortesTotal = c.Cortes.ToString(CultureInfo.InvariantCulture);
        CortesCuadraron = c.Cuadraron.ToString(CultureInfo.InvariantCulture);
        CortesFaltantes = c.Faltantes == 0 ? "0" : $"{c.Faltantes} · −{-c.MontoFaltante}";
        CortesSobrantes = c.Sobrantes == 0 ? "0" : $"{c.Sobrantes} · +{c.MontoSobrante}";
        Reemplazar(Cortes, c.Lista.Select(x => new FilaCorteViewModel(x)));
    }

    private static void Reemplazar<T>(ObservableCollection<T> coleccion, IEnumerable<T> nuevos)
    {
        coleccion.Clear();
        foreach (var n in nuevos)
        {
            coleccion.Add(n);
        }
    }

    [RelayCommand]
    private async Task ElegirPestanaAsync(OpcionViewModel opcion)
    {
        OpcionViewModel.Elegir(Pestanas, opcion);
        Pestana = (PestanaReporte)opcion.Valor!;
        Aviso = null;
        await RecargarAsync();
    }

    [RelayCommand]
    private async Task ElegirTipoAsync(OpcionViewModel opcion)
    {
        if (_periodo is not { } actual)
        {
            return;
        }

        OpcionViewModel.Elegir(Tipos, opcion);
        var tipo = (TipoPeriodo)opcion.Valor!;
        if (tipo == TipoPeriodo.Rango)
        {
            Desde = actual.Desde.ToDateTime(TimeOnly.MinValue);
            Hasta = actual.Hasta.ToDateTime(TimeOnly.MinValue);
            _periodo = PeriodoReporte.Rango(actual.Desde, actual.Hasta);
        }
        else
        {
            _periodo = PeriodoReporte.Del(tipo, actual.Hasta < _hoy ? actual.Hasta : _hoy);
        }

        await RecargarAsync();
    }

    [RelayCommand]
    private async Task MoverAsync(string pasos)
    {
        if (_periodo is { } actual)
        {
            _periodo = actual.Mover(int.Parse(pasos, CultureInfo.InvariantCulture));
            if (EsRango)
            {
                Desde = _periodo.Value.Desde.ToDateTime(TimeOnly.MinValue);
                Hasta = _periodo.Value.Hasta.ToDateTime(TimeOnly.MinValue);
            }

            await RecargarAsync();
        }
    }

    partial void OnDesdeChanged(DateTime? value) => _ = CambiarRangoAsync();

    partial void OnHastaChanged(DateTime? value) => _ = CambiarRangoAsync();

    private async Task CambiarRangoAsync()
    {
        if (!EsRango || Desde is not { } desde || Hasta is not { } hasta)
        {
            return;
        }

        var nuevo = PeriodoReporte.Rango(DateOnly.FromDateTime(desde), DateOnly.FromDateTime(hasta));
        if (nuevo != _periodo)
        {
            _periodo = nuevo;
            await RecargarAsync();
        }
    }

    [RelayCommand]
    private void ElegirDesglose(OpcionViewModel opcion)
    {
        OpcionViewModel.Elegir(Desgloses, opcion);
        MostrarDesglose();
    }

    [RelayCommand]
    private async Task ExportarAsync()
    {
        if (_periodo is not { } periodo)
        {
            return;
        }

        var pestana = Pestana;
        var titulo = Pestanas.Single(p => p.Seleccionado).Texto;
        var nombre = $"Reporte {titulo} {periodo.Desde:yyyy-MM-dd} al {periodo.Hasta:yyyy-MM-dd}.xlsx";
        if (PedirRuta?.Invoke(nombre) is not { } ruta)
        {
            return;
        }

        var exportado = await ejecutor.EjecutarAsync<ReportesService, Resultado>(r => r.ExportarExcelAsync(pestana, periodo, ruta));
        Mensaje = exportado.EsFalla ? exportado.MensajeError : null;
        Aviso = exportado.EsExito ? $"Excel guardado en {ruta}" : null;
    }

    [RelayCommand]
    private async Task ImprimirAsync()
    {
        if (_periodo is not { } periodo)
        {
            return;
        }

        var pestana = Pestana;
        var impreso = await ejecutor.EjecutarAsync<ReportesService, Resultado>(r => r.ImprimirAsync(pestana, periodo));
        Mensaje = impreso.EsFalla ? impreso.MensajeError : null;
        Aviso = impreso.EsExito ? "Resumen enviado a la impresora de tickets." : null;
    }
}
