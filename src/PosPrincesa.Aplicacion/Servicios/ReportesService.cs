using System.Globalization;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Reportes (RF-54 a RF-63): toda estadística vive aquí y solo la ve el Dueño (sección 7). Ingresos según
/// RN-11, egresos = gastos (RN-14: los retiros van aparte) y utilidad aproximada RN-15.
/// </summary>
public sealed class ReportesService(
    IConsultasReportes consultas,
    IRepositorioGastos gastos,
    IRepositorioCuentas cuentas,
    IRepositorioClientes clientes,
    IRepositorioCatalogo catalogo,
    IRepositorioConfiguracion configuracion,
    IExportador exportador,
    IImpresoraTickets impresora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    private const string SoloDueno = "Solo el dueño ve los reportes.";
    private const string SinCliente = "Sin cliente registrado";
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public PeriodoReporte PeriodoInicial() => PeriodoReporte.Del(TipoPeriodo.Semana, reloj.HoyLocal);

    public DateOnly Hoy() => reloj.HoyLocal;

    // ============ Ventas (04) ============

    public async Task<Resultado<ReporteVentasDto>> VentasAsync(PeriodoReporte periodo, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<ReporteVentasDto>("permiso.denegado", SoloDueno);
        }

        var (desde, hasta) = Utc(periodo);
        var ventas = await consultas.VentasCobradasEntreAsync(desde, hasta, cancelacion);
        var abonos = await consultas.AbonosEntreAsync(desde, hasta, cancelacion);
        var deGastos = await gastos.EntreAsync(desde, hasta, cancelacion);

        // RN-11: ventas cobradas de contado + abonos. Una venta cancelada ya no es ingreso.
        var ingresos = CalculadoraIngresos.Ingresos(ventas, abonos);
        var egresos = CalculadoraIngresos.Gastos(deGastos);

        var anterior = periodo.Anterior();
        var (desdeAnterior, hastaAnterior) = Utc(anterior);
        var ingresosAnteriores = CalculadoraIngresos.Ingresos(
            await consultas.VentasCobradasEntreAsync(desdeAnterior, hastaAnterior, cancelacion),
            await consultas.AbonosEntreAsync(desdeAnterior, hastaAnterior, cancelacion));

        var porDia = periodo.CadaDia().Select(dia => new MovimientoDia(
            dia,
            CalculadoraIngresos.Ingresos(ventas.Where(v => Dia(v.CobradaUtc!.Value) == dia), abonos.Where(a => Dia(a.FechaUtc) == dia)),
            CalculadoraIngresos.Gastos(deGastos.Where(g => Dia(g.FechaUtc) == dia)))).ToList();
        // D-78: los días que todavía no llegan se dibujan en la gráfica, pero no cuentan en el promedio ni en el día más flojo.
        var estadistica = EstadisticaDias.De(porDia.Where(d => d.Dia <= reloj.HoyLocal).ToList());
        var tope = porDia.Select(d => Math.Max(d.Ingresos.Valor, d.Egresos.Valor)).DefaultIfEmpty(0m).Max();
        var dias = porDia.Select(d => new DiaGraficaDto(
            d.Dia, d.Ingresos, d.Egresos, Proporcion(d.Ingresos.Valor, tope), Proporcion(d.Egresos.Valor, tope),
            estadistica.MejorDia?.Dia == d.Dia)).ToList();

        var nombres = await consultas.NombresUsuariosAsync(cancelacion);
        var ultimo = await consultas.UltimoCorteAsync(cancelacion);
        var ultimoCorte = ultimo is { CierreUtc: { } cierre, Diferencia: { } diferencia }
            ? new UltimoCorteDto(reloj.ALocal(cierre), nombres.GetValueOrDefault(ultimo.UsuarioId, string.Empty), diferencia)
            : null;

        var saldos = await SaldosPorClienteAsync(cancelacion);
        return Resultado.Exito(new ReporteVentasDto(
            periodo,
            ingresos,
            egresos,
            CalculadoraIngresos.UtilidadAproximada(ingresos, egresos),
            ingresosAnteriores,
            CalculadoraReportes.CambioPorcentual(ingresos, ingresosAnteriores),
            ultimoCorte,
            dias,
            estadistica.PromedioIngresos,
            Proporcion(estadistica.PromedioIngresos.Valor, tope),
            dias.FirstOrDefault(d => d.Dia == estadistica.MejorDia?.Dia),
            dias.FirstOrDefault(d => d.Dia == estadistica.PeorDia?.Dia),
            await AlertasAsync(periodo, ventas, saldos, nombres, cancelacion),
            saldos.Take(5).ToList(),
            await DesglosesAsync(ventas.Where(v => v.Estado == EstadoVenta.Cobrada).ToList(), nombres, cancelacion)));
    }

    /// <summary>
    /// RF-61. Faltantes y sobrantes de caja, descuentos sobre el límite, cancelaciones, gastos fuera de lo
    /// habitual (D-92) y cuentas vencidas. Sin alerta de respaldo pendiente (D-89).
    /// </summary>
    private async Task<IReadOnlyList<AlertaDto>> AlertasAsync(
        PeriodoReporte periodo, IReadOnlyList<Venta> ventas, IReadOnlyList<SaldoClienteDto> saldos, IReadOnlyDictionary<int, string> nombres, CancellationToken cancelacion)
    {
        var (desde, hasta) = Utc(periodo);
        var alertas = new List<AlertaDto>();
        foreach (var corte in (await consultas.CortesEntreAsync(desde, hasta, cancelacion)).Where(c => c.Diferencia is { EsCero: false }))
        {
            var diferencia = corte.Diferencia!.Value;
            var cuando = reloj.ALocal(corte.AperturaUtc).ToString("dddd d MMM, HH:mm", Espanol);
            alertas.Add(new AlertaDto(
                GravedadAlerta.Grave,
                diferencia.EsNegativo ? $"Faltante de caja: −{-diferencia}" : $"Sobrante de caja: +{diferencia}",
                $"Turno de {nombres.GetValueOrDefault(corte.UsuarioId, string.Empty)} del {cuando}.{(string.IsNullOrWhiteSpace(corte.Motivo) ? string.Empty : $" Qué pasó: {corte.Motivo}")}"));
        }

        var sobreLimite = ventas.Count(v => v.Estado == EstadoVenta.Cobrada && v.DescuentoAutorizadoPor is not null);
        if (sobreLimite > 0)
        {
            alertas.Add(new AlertaDto(GravedadAlerta.Grave, sobreLimite == 1 ? "1 descuento sobre el límite" : $"{sobreLimite} descuentos sobre el límite",
                "Autorizados con el PIN del dueño. El detalle está en la pestaña Descuentos."));
        }

        var canceladas = await consultas.VentasCanceladasEntreAsync(desde, hasta, cancelacion);
        if (canceladas > 0)
        {
            alertas.Add(new AlertaDto(GravedadAlerta.Grave, canceladas == 1 ? "1 venta cancelada" : $"{canceladas} ventas canceladas",
                "Cada cancelación queda en la bitácora con su motivo y quién la autorizó."));
        }

        // D-92: cada gasto del periodo contra su categoría en las 4 semanas antes de su día.
        var referencia = periodo.Desde.AddDays(-DetectorGastosInusuales.DiasDeReferencia).ToDateTime(TimeOnly.MinValue);
        var conAnteriores = await gastos.EntreAsync(reloj.AUtc(referencia), hasta, cancelacion);
        var nombresCategoria = (await gastos.TodasLasCategoriasAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        foreach (var gasto in conAnteriores.Where(g => g.FechaUtc >= desde))
        {
            var dia = Dia(gasto.FechaUtc);
            var promedio = DetectorGastosInusuales.Promedio(dia, conAnteriores
                .Where(g => g.CategoriaGastoId == gasto.CategoriaGastoId && g.Id != gasto.Id)
                .Select(g => new GastoDelDia(Dia(g.FechaUtc), g.Monto)));
            if (DetectorGastosInusuales.EsFueraDeLoHabitual(gasto.Monto, promedio))
            {
                var categoria = nombresCategoria.GetValueOrDefault(gasto.CategoriaGastoId, "Gasto");
                alertas.Add(new AlertaDto(GravedadAlerta.Aviso,
                    $"Gasto fuera de lo habitual: {categoria} {gasto.Monto}",
                    $"{dia.ToString("dddd d MMM", Espanol)}. Es más del doble de lo que se gastó en promedio en {categoria.ToLower(Espanol)} las 4 semanas anteriores ({promedio})."));
            }
        }

        var vencidas = saldos.Where(s => s.Estado == EstadoCuenta.Vencida).ToList();
        if (vencidas.Count > 0)
        {
            alertas.Add(new AlertaDto(GravedadAlerta.Aviso,
                vencidas.Count == 1 ? "1 cliente con cuenta vencida" : $"{vencidas.Count} clientes con cuenta vencida",
                $"Deben {Dinero.Suma(vencidas.Select(v => v.Vencido))} ya vencidos. Hoy, no solo en este periodo."));
        }

        return alertas;
    }

    /// <summary>RF-58 (D-79): ventas cobradas, a crédito incluidas, agrupadas; la barra es el importe.</summary>
    private async Task<IReadOnlyDictionary<TipoDesglose, IReadOnlyList<BarraDto>>> DesglosesAsync(
        IReadOnlyList<Venta> ventas, IReadOnlyDictionary<int, string> nombres, CancellationToken cancelacion)
    {
        var productos = (await catalogo.ProductosAsync(cancelacion)).ToDictionary(p => p.Id);
        var categorias = (await catalogo.CategoriasAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        var tipos = (await catalogo.TiposClienteAsync(cancelacion)).ToDictionary(t => t.Id, t => t.Nombre);
        var deClientes = (await clientes.ListarTodosAsync(cancelacion)).ToDictionary(c => c.Id);
        var turnos = (await consultas.TurnosAsync(ventas.Select(v => v.TurnoId).Distinct().ToList(), cancelacion)).ToDictionary(t => t.Id);

        var renglones = ventas.SelectMany(v => v.Renglones.Select(r => (Venta: v, Renglon: r))).ToList();

        IReadOnlyList<BarraDto> PorRenglon(Func<RenglonVenta, string> clave) => Barras(
            renglones.GroupBy(x => clave(x.Renglon)).Select(g => (g.Key, Dinero.Suma(g.Select(x => x.Renglon.Importe)), TextoCantidad(g.Select(x => x.Renglon.Cantidad)))));

        // El descuento es de la venta entera: en estas agrupaciones cuenta el total cobrado (RN-03).
        IReadOnlyList<BarraDto> PorVenta(Func<Venta, string> clave) => Barras(
            ventas.GroupBy(clave).Select(g => (g.Key, Dinero.Suma(g.Select(v => v.Total)), g.Count() == 1 ? "1 venta" : $"{g.Count()} ventas")));

        string TipoDe(Venta v) =>
            v.ClienteId is { } id && deClientes.TryGetValue(id, out var c) ? tipos.GetValueOrDefault(c.TipoClienteId, string.Empty)
            : v.TipoClienteId is { } tipo ? tipos.GetValueOrDefault(tipo, "Sin tipo") : "Sin tipo";

        string TurnoDe(Venta v) => turnos.TryGetValue(v.TurnoId, out var t)
            ? $"{nombres.GetValueOrDefault(t.UsuarioId, string.Empty)} · {reloj.ALocal(t.AperturaUtc).ToString("ddd d MMM HH:mm", Espanol)}"
            : $"Turno {v.TurnoId}";

        return new Dictionary<TipoDesglose, IReadOnlyList<BarraDto>>
        {
            [TipoDesglose.Producto] = PorRenglon(r => r.NombreProducto),
            [TipoDesglose.Categoria] = PorRenglon(r => productos.TryGetValue(r.ProductoId, out var p) ? categorias.GetValueOrDefault(p.CategoriaId, "Sin categoría") : "Sin categoría"),
            [TipoDesglose.TipoCliente] = PorVenta(TipoDe),
            [TipoDesglose.Cliente] = PorVenta(v => v.ClienteId is { } id && deClientes.TryGetValue(id, out var c) ? c.Nombre : SinCliente),
            [TipoDesglose.Cajero] = PorVenta(v => nombres.GetValueOrDefault(v.UsuarioId, string.Empty)),
            [TipoDesglose.Turno] = PorVenta(TurnoDe),
        };
    }

    private static string TextoCantidad(IEnumerable<Cantidad> cantidades)
    {
        // RN-13: los kilos y las piezas son solo estadística; se suman por separado.
        var partes = cantidades.GroupBy(c => c.Unidad).OrderBy(g => g.Key)
            .Select(g => Cantidad.DesdeMilesimas(g.Sum(c => c.Milesimas), g.Key).ToString());
        return string.Join(" · ", partes);
    }

    // ============ Gastos (04b) ============

    public async Task<Resultado<ReporteGastosDto>> GastosAsync(PeriodoReporte periodo, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<ReporteGastosDto>("permiso.denegado", SoloDueno);
        }

        var (desde, hasta) = Utc(periodo);
        var deGastos = await gastos.EntreAsync(desde, hasta, cancelacion);
        var categorias = await gastos.TodasLasCategoriasAsync(cancelacion);
        var nombreCategoria = categorias.ToDictionary(c => c.Id, c => c.Nombre);
        var retiros = (await gastos.MovimientosEntreAsync(desde, hasta, cancelacion)).Where(m => m.Tipo == TipoMovimientoEfectivo.RetiroDueno);

        // Como el prototipo: todas las categorías activas, también en $0.00; una inactiva solo si tuvo gastos.
        var porCategoria = Barras(
            categorias.Where(c => c.Activa || deGastos.Any(g => g.CategoriaGastoId == c.Id))
                .Select(c => (c.Nombre, Dinero.Suma(deGastos.Where(g => g.CategoriaGastoId == c.Id).Select(g => g.Monto)), string.Empty)),
            incluirCeros: true);

        var masGrandes = deGastos.OrderByDescending(g => g.Monto.Valor).ThenBy(g => g.FechaUtc).Take(5)
            .Select(g => new GastoGrandeDto(
                reloj.ALocal(g.FechaUtc),
                string.Join(" · ", new[] { nombreCategoria.GetValueOrDefault(g.CategoriaGastoId, "Gasto"), g.Proveedor, g.FormaPago == FormaPago.Efectivo ? null : GastoService.Texto(g.FormaPago).ToLower(Espanol) }
                    .Where(t => !string.IsNullOrWhiteSpace(t))),
                g.Monto))
            .ToList();

        var hoy = reloj.HoyLocal;
        var proximo = (await gastos.RecurrentesActivosAsync(cancelacion)).OrderBy(r => r.ProximoPago).FirstOrDefault();
        return Resultado.Exito(new ReporteGastosDto(
            periodo,
            CalculadoraIngresos.Gastos(deGastos),
            Dinero.Suma(deGastos.Where(g => g.FormaPago == FormaPago.Efectivo).Select(g => g.Monto)),
            Dinero.Suma(deGastos.Where(g => g.FormaPago != FormaPago.Efectivo).Select(g => g.Monto)),
            Dinero.Suma(retiros.Select(r => r.Monto)),
            porCategoria,
            masGrandes,
            proximo is null ? null : new RecurrenteDto(
                proximo.Id, proximo.Nombre, proximo.ProximoPago, CalendarioGasto.DiasParaPago(proximo.ProximoPago, hoy), proximo.Monto, proximo.Aproximado,
                CalendarioGasto.EnAviso(proximo.ProximoPago, proximo.AvisarDiasAntes, hoy), proximo.FormaPagoHabitual, proximo.Proveedor)));
    }

    // ============ Cuentas por cobrar (04c) ============

    public async Task<Resultado<ReporteCuentasDto>> CuentasAsync(PeriodoReporte periodo, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<ReporteCuentasDto>("permiso.denegado", SoloDueno);
        }

        var umbral = (await configuracion.ObtenerAsync(cancelacion)).UmbralPorVencerDias;
        var hoy = reloj.HoyLocal;
        var tickets = await cuentas.ConSaldoAsync(cancelacion);
        var saldos = await SaldosPorClienteAsync(cancelacion);
        var (desde, hasta) = Utc(periodo);
        var abonos = await consultas.AbonosEntreAsync(desde, hasta, cancelacion);

        var porVencer = tickets.Where(t => ClasificadorCuenta.Clasificar(t.Vencimiento, hoy, umbral) == EstadoCuenta.PorVencer).ToList();
        var antiguedad = Enum.GetValues<AntiguedadSaldo>().Select(a => (
            a switch
            {
                AntiguedadSaldo.AlCorriente => "Al corriente",
                AntiguedadSaldo.PorVencer => "Por vencer",
                AntiguedadSaldo.Vencido1a7 => "Vencido 1 a 7 días",
                _ => "Vencido más de 7 días",
            },
            Dinero.Suma(tickets.Where(t => ClasificadorAntiguedad.Clasificar(t.Vencimiento, hoy, umbral) == a).Select(t => t.Saldo)),
            string.Empty));

        return Resultado.Exito(new ReporteCuentasDto(
            periodo,
            hoy,
            umbral,
            Dinero.Suma(saldos.Select(s => s.Saldo)),
            Dinero.Suma(saldos.Select(s => s.Vencido)),
            saldos.Count(s => s.Vencido.EsPositivo),
            Dinero.Suma(porVencer.Select(t => t.Saldo)),
            porVencer.Count,
            Dinero.Suma(abonos.Select(a => a.Monto)),
            abonos.Count,
            saldos,
            Barras(antiguedad, incluirCeros: true, ordenar: false)));
    }

    /// <summary>Saldo de hoy por cliente, primero los vencidos y los más atrasados (RN-09).</summary>
    private async Task<IReadOnlyList<SaldoClienteDto>> SaldosPorClienteAsync(CancellationToken cancelacion)
    {
        var umbral = (await configuracion.ObtenerAsync(cancelacion)).UmbralPorVencerDias;
        var hoy = reloj.HoyLocal;
        var deClientes = (await clientes.ListarTodosAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        return (await cuentas.ConSaldoAsync(cancelacion))
            .GroupBy(t => t.ClienteId)
            .Select(g =>
            {
                var estados = g.Select(t => (Ticket: t, Estado: ClasificadorCuenta.Clasificar(t.Vencimiento, hoy, umbral))).ToList();
                return new SaldoClienteDto(
                    g.Key,
                    deClientes.GetValueOrDefault(g.Key, string.Empty),
                    g.Count(),
                    Dinero.Suma(g.Select(t => t.Saldo)),
                    Dinero.Suma(estados.Where(e => e.Estado == EstadoCuenta.Vencida).Select(e => e.Ticket.Saldo)),
                    g.Max(t => ClasificadorAntiguedad.DiasDeAtraso(t.Vencimiento, hoy)),
                    estados.Max(e => e.Estado),
                    g.Min(t => t.Vencimiento));
            })
            .OrderByDescending(s => s.Estado)
            .ThenByDescending(s => s.DiasAtraso)
            .ThenByDescending(s => s.Saldo.Valor)
            .ToList();
    }

    // ============ Descuentos (04d) ============

    public async Task<Resultado<ReporteDescuentosDto>> DescuentosAsync(PeriodoReporte periodo, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<ReporteDescuentosDto>("permiso.denegado", SoloDueno);
        }

        var (desde, hasta) = Utc(periodo);
        var conDescuento = (await consultas.VentasCobradasEntreAsync(desde, hasta, cancelacion))
            .Where(v => v.Estado == EstadoVenta.Cobrada && v.Descuento.EsPositivo)
            .OrderByDescending(v => v.CobradaUtc)
            .ToList();
        var nombres = await consultas.NombresUsuariosAsync(cancelacion);
        var deClientes = (await clientes.ListarTodosAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        var tipos = (await catalogo.TiposClienteAsync(cancelacion)).ToDictionary(t => t.Id, t => t.Nombre);

        var filas = conDescuento.Select(v => new DescuentoDto(
            reloj.ALocal(v.CobradaUtc!.Value),
            v.Folio!.Value,
            v.ClienteId is { } id ? deClientes.GetValueOrDefault(id, string.Empty) : v.TipoClienteId is { } tipo ? tipos.GetValueOrDefault(tipo, SinCliente) : SinCliente,
            nombres.GetValueOrDefault(v.UsuarioId, string.Empty),
            CalculadoraReportes.PorcentajeDescuento(v.Descuento, v.Subtotal),
            v.Descuento,
            v.MotivoDescuento,
            v.DescuentoAutorizadoPor is { } autorizo ? nombres.GetValueOrDefault(autorizo, string.Empty) : null,
            v.DescuentoAutorizadoPor is not null)).ToList();

        var porCajero = Barras(filas.GroupBy(f => f.Cajero).Select(g =>
        {
            var sobre = g.Count(f => f.SobreLimite);
            var detalle = $"{(g.Count() == 1 ? "1 venta" : $"{g.Count()} ventas")}, {(sobre == 0 ? "ninguna" : sobre.ToString(Espanol))} sobre el límite";
            return (g.Key, Dinero.Suma(g.Select(f => f.Monto)), detalle);
        }));

        return Resultado.Exito(new ReporteDescuentosDto(
            periodo,
            Dinero.Suma(filas.Select(f => f.Monto)),
            filas.Count,
            filas.Count(f => f.SobreLimite),
            await consultas.EnBitacoraEntreAsync(AccionBitacora.DescuentoRechazado, desde, hasta, cancelacion),
            (await configuracion.ObtenerAsync(cancelacion)).LimiteDescuento,
            filas,
            porCajero));
    }

    // ============ Cortes de caja (04e) ============

    public async Task<Resultado<ReporteCortesDto>> CortesAsync(PeriodoReporte periodo, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<ReporteCortesDto>("permiso.denegado", SoloDueno);
        }

        var (desde, hasta) = Utc(periodo);
        var nombres = await consultas.NombresUsuariosAsync(cancelacion);
        var lista = (await consultas.CortesEntreAsync(desde, hasta, cancelacion))
            .Select(t => new CorteReporteDto(
                reloj.ALocal(t.AperturaUtc),
                reloj.ALocal(t.CierreUtc!.Value),
                nombres.GetValueOrDefault(t.UsuarioId, string.Empty),
                t.EfectivoEsperado ?? Dinero.Cero,
                t.EfectivoContado ?? Dinero.Cero,
                t.Diferencia ?? Dinero.Cero,
                t.Motivo))
            .ToList();

        var faltantes = lista.Where(c => c.Diferencia.EsNegativo).ToList();
        var sobrantes = lista.Where(c => c.Diferencia.EsPositivo).ToList();
        return Resultado.Exito(new ReporteCortesDto(
            periodo,
            lista.Count,
            lista.Count(c => c.Diferencia.EsCero),
            faltantes.Count,
            Dinero.Suma(faltantes.Select(c => c.Diferencia)),
            sobrantes.Count,
            Dinero.Suma(sobrantes.Select(c => c.Diferencia)),
            lista));
    }

    // ============ Exportar e imprimir (RF-63) ============

    /// <summary>RF-63: guarda la pestaña en un archivo de Excel, una hoja por tabla (D-80).</summary>
    public async Task<Resultado> ExportarExcelAsync(PestanaReporte pestana, PeriodoReporte periodo, string ruta, CancellationToken cancelacion = default)
    {
        var contenido = await ContenidoAsync(pestana, periodo, cancelacion);
        if (contenido.EsFalla)
        {
            return contenido;
        }

        return await exportador.ReporteExcelAsync(contenido.Valor.Titulo, contenido.Valor.Tablas, ruta, cancelacion);
    }

    /// <summary>RF-63, D-81: un resumen corto de la pestaña en la impresora de tickets.</summary>
    public async Task<Resultado> ImprimirAsync(PestanaReporte pestana, PeriodoReporte periodo, CancellationToken cancelacion = default)
    {
        var contenido = await ContenidoAsync(pestana, periodo, cancelacion);
        if (contenido.EsFalla)
        {
            return contenido;
        }

        var lineas = new List<string> { contenido.Valor.Titulo, TextoPeriodo(periodo), string.Empty };
        lineas.AddRange(contenido.Valor.Resumen);
        var impreso = await impresora.ImprimirTextoAsync(lineas, cancelacion);
        return impreso.Errores.Any(e => e.Codigo == CodigosVenta.ImpresoraNoConfigurada)
            ? Resultado.Falla(CodigosVenta.ImpresoraNoConfigurada, "No hay impresora elegida. Se elige en Ajustes → Impresora.")
            : impreso;
    }

    private sealed record ContenidoReporte(string Titulo, IReadOnlyList<TablaReporte> Tablas, IReadOnlyList<string> Resumen);

    private async Task<Resultado<ContenidoReporte>> ContenidoAsync(PestanaReporte pestana, PeriodoReporte periodo, CancellationToken cancelacion)
    {
        static IReadOnlyList<object?> Fila(params object?[] celdas) => celdas;
        static string Fecha(DateTime fecha) => fecha.ToString("dd/MM/yyyy HH:mm", Espanol);
        static TablaReporte Barras(string titulo, string columna, IEnumerable<BarraDto> barras, string? detalle = null) => new(
            titulo,
            detalle is null ? [columna, "Importe"] : [columna, detalle, "Importe"],
            barras.Select(b => detalle is null ? Fila(b.Nombre, b.Monto.Valor) : Fila(b.Nombre, b.Detalle, b.Monto.Valor)).ToList());

        switch (pestana)
        {
            case PestanaReporte.Ventas:
            {
                var r = await VentasAsync(periodo, cancelacion);
                if (r.EsFalla)
                {
                    return Resultado<ContenidoReporte>.DesdeFalla(r);
                }

                var v = r.Valor;
                var resumen = new TablaReporte("Resumen", ["Concepto", "Monto"],
                [
                    Fila("Ingresos", v.Ingresos.Valor),
                    Fila("Egresos (gastos)", v.Egresos.Valor),
                    Fila("Saldo (utilidad aproximada)", v.Saldo.Valor),
                    Fila("Ingresos del periodo anterior", v.IngresosPeriodoAnterior.Valor),
                    Fila(CalculadoraIngresos.LeyendaUtilidad, null),
                ]);
                var porDia = new TablaReporte("Por día", ["Día", "Ingresos", "Egresos"],
                    v.Dias.Select(d => Fila(d.Dia.ToString("ddd dd/MM/yyyy", Espanol), d.Ingresos.Valor, d.Egresos.Valor)).ToList());
                var tablas = new List<TablaReporte> { resumen, porDia };
                tablas.AddRange(v.Desgloses.Select(d => Barras($"Por {NombreDesglose(d.Key).ToLower(Espanol)}", NombreDesglose(d.Key), d.Value, "Cantidad")));
                return Resultado.Exito(new ContenidoReporte("Reporte de ventas", tablas,
                [
                    $"Ingresos:  {v.Ingresos}",
                    $"Egresos:   {v.Egresos}",
                    $"Saldo:     {v.Saldo}",
                    CalculadoraIngresos.LeyendaUtilidad,
                    .. v.Desgloses[TipoDesglose.Producto].Take(10).Select(b => $"{b.Nombre}: {b.Detalle} {b.Monto}"),
                ]));
            }

            case PestanaReporte.Gastos:
            {
                var r = await GastosAsync(periodo, cancelacion);
                if (r.EsFalla)
                {
                    return Resultado<ContenidoReporte>.DesdeFalla(r);
                }

                var g = r.Valor;
                return Resultado.Exito(new ContenidoReporte("Reporte de gastos",
                [
                    new TablaReporte("Resumen", ["Concepto", "Monto"],
                    [
                        Fila("Gastos", g.Total.Valor),
                        Fila("Pagados con efectivo de la caja", g.Efectivo.Valor),
                        Fila("Pagados con transferencia o tarjeta", g.TransferenciaOTarjeta.Valor),
                        Fila("Retiros del dueño (no cuentan como gasto)", g.Retiros.Valor),
                    ]),
                    Barras("Por categoría", "Categoría", g.PorCategoria),
                    new TablaReporte("Gastos más grandes", ["Fecha", "Concepto", "Monto"], g.MasGrandes.Select(x => Fila(Fecha(x.FechaLocal), x.Concepto, x.Monto.Valor)).ToList()),
                ],
                [
                    $"Gastos:          {g.Total}",
                    $"Efectivo caja:   {g.Efectivo}",
                    $"Transf./tarjeta: {g.TransferenciaOTarjeta}",
                    $"Retiros (aparte): {g.Retiros}",
                    .. g.PorCategoria.Where(b => b.Monto.EsPositivo).Select(b => $"{b.Nombre}: {b.Monto}"),
                ]));
            }

            case PestanaReporte.Cuentas:
            {
                var r = await CuentasAsync(periodo, cancelacion);
                if (r.EsFalla)
                {
                    return Resultado<ContenidoReporte>.DesdeFalla(r);
                }

                var c = r.Valor;
                return Resultado.Exito(new ContenidoReporte("Cuentas por cobrar",
                [
                    new TablaReporte("Saldo por cliente", ["Cliente", "Tickets", "Saldo", "Vencido", "Días de atraso", "Estado"],
                        c.Clientes.Select(s => Fila(s.Nombre, s.Tickets, s.Saldo.Valor, s.Vencido.Valor, s.DiasAtraso, TextoEstado(s.Estado))).ToList()),
                    Barras("Antigüedad de los saldos", "Antigüedad", c.Antiguedad),
                    new TablaReporte("Resumen", ["Concepto", "Monto"],
                    [
                        Fila("Total por cobrar", c.Total.Valor),
                        Fila("Vencido", c.Vencido.Valor),
                        Fila("Por vencer", c.PorVencer.Valor),
                        Fila("Cobrado en el periodo", c.Cobrado.Valor),
                    ]),
                ],
                [
                    $"Por cobrar: {c.Total}",
                    $"Vencido:    {c.Vencido}",
                    $"Por vencer: {c.PorVencer}",
                    $"Cobrado:    {c.Cobrado}",
                    .. c.Clientes.Select(s => $"{s.Nombre}: {s.Saldo} {TextoEstado(s.Estado)}"),
                ]));
            }

            case PestanaReporte.Descuentos:
            {
                var r = await DescuentosAsync(periodo, cancelacion);
                if (r.EsFalla)
                {
                    return Resultado<ContenidoReporte>.DesdeFalla(r);
                }

                var d = r.Valor;
                return Resultado.Exito(new ContenidoReporte("Reporte de descuentos",
                [
                    new TablaReporte("Descuentos otorgados", ["Fecha", "Folio", "Cliente", "Cajero", "%", "Descuento", "Motivo", "Autorizó"],
                        d.Descuentos.Select(x => Fila(Fecha(x.FechaLocal), x.Folio.ToString(), x.Cliente, x.Cajero, x.Porcentaje, x.Monto.Valor, x.Motivo, x.Autorizo)).ToList()),
                    Barras("Por cajero", "Cajero", d.PorCajero, "Ventas"),
                ],
                [
                    $"Descuentos:     {d.Total}",
                    $"Ventas:         {d.Ventas}",
                    $"Sobre límite:   {d.SobreLimite}",
                    $"Rechazados:     {d.Rechazados}",
                    .. d.PorCajero.Select(b => $"{b.Nombre}: {b.Monto}"),
                ]));
            }

            default:
            {
                var r = await CortesAsync(periodo, cancelacion);
                if (r.EsFalla)
                {
                    return Resultado<ContenidoReporte>.DesdeFalla(r);
                }

                var c = r.Valor;
                return Resultado.Exito(new ContenidoReporte("Cortes de caja",
                [
                    new TablaReporte("Cortes de caja", ["Apertura", "Cierre", "Cajero", "Esperado", "Contado", "Diferencia", "Qué pasó"],
                        c.Lista.Select(x => Fila(Fecha(x.AperturaLocal), Fecha(x.CierreLocal), x.Cajero, x.Esperado.Valor, x.Contado.Valor, x.Diferencia.Valor, x.Motivo)).ToList()),
                ],
                [
                    $"Cortes:     {c.Cortes}",
                    $"Cuadraron:  {c.Cuadraron}",
                    $"Faltantes:  {c.Faltantes} ({c.MontoFaltante})",
                    $"Sobrantes:  {c.Sobrantes} ({c.MontoSobrante})",
                ]));
            }
        }
    }

    // ============ Apoyo ============

    public static string NombreDesglose(TipoDesglose tipo) => tipo switch
    {
        TipoDesglose.Producto => "Producto",
        TipoDesglose.Categoria => "Categoría",
        TipoDesglose.TipoCliente => "Tipo de cliente",
        TipoDesglose.Cliente => "Cliente",
        TipoDesglose.Cajero => "Cajero",
        _ => "Turno",
    };

    public static string TextoEstado(EstadoCuenta estado) => estado switch
    {
        EstadoCuenta.Vencida => "Vencida",
        EstadoCuenta.PorVencer => "Por vencer",
        _ => "Al corriente",
    };

    public static string TextoPeriodo(PeriodoReporte periodo) => periodo.Desde == periodo.Hasta
        ? periodo.Desde.ToString("dddd d MMM yyyy", Espanol)
        : $"{periodo.Desde.ToString("d MMM yyyy", Espanol)} al {periodo.Hasta.ToString("d MMM yyyy", Espanol)}".Replace(".", string.Empty, StringComparison.Ordinal);

    /// <summary>Ordena de mayor a menor y calcula el largo de cada barra contra la mayor.</summary>
    private static IReadOnlyList<BarraDto> Barras(IEnumerable<(string Nombre, Dinero Monto, string Detalle)> datos, bool incluirCeros = false, bool ordenar = true)
    {
        var lista = datos.Where(d => incluirCeros || !d.Monto.EsCero).ToList();
        if (ordenar)
        {
            lista = lista.OrderByDescending(d => d.Monto.Valor).ThenBy(d => d.Nombre, StringComparer.CurrentCulture).ToList();
        }

        var tope = lista.Select(d => d.Monto.Valor).DefaultIfEmpty(0m).Max();
        return lista.Select(d => new BarraDto(d.Nombre, d.Monto, d.Detalle, Proporcion(d.Monto.Valor, tope))).ToList();
    }

    private static decimal Proporcion(decimal valor, decimal tope) => tope > 0m ? Math.Clamp(valor / tope, 0m, 1m) : 0m;

    private DateOnly Dia(DateTime utc) => DateOnly.FromDateTime(reloj.ALocal(utc));

    private (DateTime Desde, DateTime Hasta) Utc(PeriodoReporte periodo) =>
        (reloj.AUtc(periodo.Desde.ToDateTime(TimeOnly.MinValue)), reloj.AUtc(periodo.Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.VerReportesBitacoraAjustesUsuariosRespaldo) == Acceso.Permitido;
}
