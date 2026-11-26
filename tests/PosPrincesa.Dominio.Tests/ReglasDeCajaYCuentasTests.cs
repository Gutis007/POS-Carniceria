using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

public class ReglasDeCajaYCuentasTests
{
    // ---------- RN-10 ----------

    [Fact]
    public void RN10_EfectivoEsperado_CorteDeAna()
    {
        // Prototipo: 500 + 6,240 + 1,000 − 1,130 − 1,000 = 5,610. Contó 5,560: faltan 50.
        var movimientos = new MovimientosTurno(
            FondoInicial: P(500m),
            VentasEfectivo: P(6240m),
            AbonosEfectivo: P(1000m),
            OtrosIngresos: Dinero.Cero,
            GastosEfectivo: P(1130m),
            RetirosDueno: P(1000m));

        var esperado = CalculadoraCorte.EfectivoEsperado(movimientos);

        Assert.Equal(P(5610m), esperado);
        Assert.Equal(P(-50m), CalculadoraCorte.Diferencia(P(5560m), esperado));
    }

    [Fact]
    public void RN10_EfectivoEsperado_ConTodosLosMovimientos()
    {
        var turno = TurnoCaja.Abrir(usuarioId: 2, P(500m), Ahora).Valor;

        var ventaEfectivo = Venta(("Bistec", Kg(1m), 185m));
        ventaEfectivo.Cobrar(Ticket(1), FormaPago.Efectivo, P(200m), null, Ahora); // Recibe 200, devuelve 15.
        var ventaTarjeta = VentaCobrada(FormaPago.Tarjeta, 300m, folio: 2);
        var ventaCancelada = VentaCobrada(FormaPago.Efectivo, 400m, folio: 3);
        ventaCancelada.Cancelar("Error", 1, Ahora);

        var cliente = Cliente();
        var cuenta = CuentaACredito(cliente, 1000m, folio: 4, Ahora);
        var abonoEfectivo = Abono.Registrar(cliente, P(250m), FormaPago.Efectivo, 2, turno.Id, Ahora, [cuenta], new Folio(SerieFolio.Abono, 1)).Valor;
        var abonoTransferencia = Abono.Registrar(cliente, P(100m), FormaPago.Transferencia, 2, turno.Id, Ahora, [cuenta], new Folio(SerieFolio.Abono, 2)).Valor;

        var gastoEfectivo = Gasto.Registrar(1, P(80m), FormaPago.Efectivo, 2, turno.Id, Ahora, proveedor: "Hielos Colima").Valor;
        var gastoTransferencia = Gasto.Registrar(1, P(900m), FormaPago.Transferencia, 2, turno.Id, Ahora).Valor;

        var otroIngreso = MovimientoEfectivo.Registrar(turno.Id, TipoMovimientoEfectivo.OtroIngreso, P(50m), "Cambio del banco", 1, Ahora).Valor;
        var retiro = MovimientoEfectivo.Registrar(turno.Id, TipoMovimientoEfectivo.RetiroDueno, P(120m), null, 1, Ahora).Valor;

        var resumen = CalculadoraCorte.Resumir(
            turno.FondoInicial,
            [ventaEfectivo, ventaTarjeta, ventaCancelada],
            [abonoEfectivo, abonoTransferencia],
            [gastoEfectivo, gastoTransferencia],
            [otroIngreso, retiro]);

        // 500 + 185 + 250 + 50 − 80 − 120 = 785
        Assert.Equal(P(185m), resumen.VentasEfectivo);
        Assert.Equal(P(785m), CalculadoraCorte.EfectivoEsperado(resumen));
    }

    [Fact]
    public void RN10_CerrarTurno_GuardaDiferencia()
    {
        var turno = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;
        turno.Cerrar(P(5610m), P(5560m), "Faltó cambio", Ahora.AddHours(8));

        Assert.False(turno.EstaAbierto);
        Assert.Equal(P(-50m), turno.Diferencia);
        Assert.True(turno.Cerrar(P(1m), P(1m), null, Ahora).EsFalla);
    }

    // ---------- RN-11, RN-14 y RN-15 ----------

    [Fact]
    public void RN11_VentaACredito_NoEsIngresoHastaQueSeAbona()
    {
        var cliente = Cliente();
        var ventaCredito = VentaACredito(cliente, 1000m, folio: 1, Ahora);
        var cuenta = CuentaPorCobrar.Crear(ventaCredito, cliente, DateOnly.FromDateTime(Ahora));
        var contado = VentaCobrada(FormaPago.Efectivo, 300m, folio: 2);
        var cancelada = VentaCobrada(FormaPago.Tarjeta, 200m, folio: 3);
        cancelada.Cancelar("Error", 1, Ahora);

        Assert.Equal(P(300m), CalculadoraIngresos.Ingresos([contado, cancelada, ventaCredito], []));

        var abono = Abono.Registrar(cliente, P(400m), FormaPago.Efectivo, 1, null, Ahora, [cuenta], new Folio(SerieFolio.Abono, 3)).Valor;
        Assert.Equal(P(700m), CalculadoraIngresos.Ingresos([contado, cancelada, ventaCredito], [abono]));
    }

    [Fact]
    public void RN14_RetirosDelDueno_NoSonGastosNiBajanLaUtilidad()
    {
        var gastos = CalculadoraIngresos.Gastos([Gasto.Registrar(1, P(1130m), FormaPago.Efectivo, 1, null, Ahora).Valor]);
        var utilidad = CalculadoraIngresos.UtilidadAproximada(P(7240m), gastos);

        // El retiro de $1,000 del corte de Ana resta efectivo pero no aparece en la utilidad.
        Assert.Equal(P(6110m), utilidad);
    }

    [Fact]
    public void RN15_UtilidadAproximada_EsIngresosMenosGastos_ConLeyenda()
    {
        Assert.Equal(P(-50m), CalculadoraIngresos.UtilidadAproximada(P(100m), P(150m)));
        Assert.Contains("no sustituye a la contabilidad", CalculadoraIngresos.LeyendaUtilidad);
    }

    // ---------- RN-18 (D-11) ----------

    [Fact]
    public void RN18_Abono_VaPrimeroAlTicketMasAntiguo()
    {
        var cliente = Cliente();
        var reciente = CuentaACredito(cliente, 1850m, folio: 110, new DateTime(2026, 10, 31, 18, 0, 0, DateTimeKind.Utc));
        var antigua = CuentaACredito(cliente, 1420m, folio: 101, new DateTime(2026, 10, 25, 18, 0, 0, DateTimeKind.Utc));

        var abono = Abono.Registrar(cliente, P(1000m), FormaPago.Efectivo, 1, null, Ahora, [reciente, antigua], new Folio(SerieFolio.Abono, 4)).Valor;

        Assert.Equal(P(420m), antigua.Saldo);
        Assert.Equal(P(1850m), reciente.Saldo);
        Assert.Single(abono.Aplicaciones);
    }

    [Fact]
    public void RN18_LoQueSobraPasaAlSiguienteTicket()
    {
        var cliente = Cliente();
        var t1 = CuentaACredito(cliente, 420m, folio: 101, new DateTime(2026, 10, 25, 18, 0, 0, DateTimeKind.Utc));
        var t2 = CuentaACredito(cliente, 1850m, folio: 110, new DateTime(2026, 10, 31, 18, 0, 0, DateTimeKind.Utc));

        var abono = Abono.Registrar(cliente, P(1000m), FormaPago.Efectivo, 1, null, Ahora, [t2, t1], new Folio(SerieFolio.Abono, 5)).Valor;

        Assert.True(t1.EstaSaldada);
        Assert.Equal(P(1270m), t2.Saldo);
        Assert.Equal([P(420m), P(580m)], abono.Aplicaciones.Select(a => a.Monto));
        Assert.Equal(Dinero.Cero, cliente.SaldoAFavor);
    }

    [Fact]
    public void RN18_LoQueSobraDelUltimoTicket_QuedaComoSaldoAFavor()
    {
        var cliente = Cliente();
        var t1 = CuentaACredito(cliente, 420m, folio: 101, new DateTime(2026, 10, 25, 18, 0, 0, DateTimeKind.Utc));
        var t2 = CuentaACredito(cliente, 1850m, folio: 110, new DateTime(2026, 10, 31, 18, 0, 0, DateTimeKind.Utc));

        var abono = Abono.Registrar(cliente, P(2500m), FormaPago.Efectivo, 1, null, Ahora, [t1, t2], new Folio(SerieFolio.Abono, 6)).Valor;

        Assert.True(t1.EstaSaldada && t2.EstaSaldada);
        Assert.Equal(P(230m), abono.SaldoAFavorGenerado);
        Assert.Equal(P(230m), cliente.SaldoAFavor);
    }

    [Fact]
    public void RN18_SaldoAFavor_SeAplicaALaSiguienteVentaACredito()
    {
        var cliente = Cliente();
        var t1 = CuentaACredito(cliente, 100m, folio: 1, Ahora.AddDays(-3));
        Abono.Registrar(cliente, P(330m), FormaPago.Efectivo, 1, null, Ahora, [t1], new Folio(SerieFolio.Abono, 7));

        var nueva = CuentaACredito(cliente, 500m, folio: 2, Ahora);

        Assert.Equal(P(500m), nueva.MontoOriginal);
        Assert.Equal(P(270m), nueva.Saldo);
        Assert.Equal(Dinero.Cero, cliente.SaldoAFavor);
    }

    [Fact]
    public void RN18_AbonoCeroOACredito_Falla()
    {
        var cliente = Cliente();
        var cuenta = CuentaACredito(cliente, 100m, 1, Ahora);
        Assert.True(Abono.Registrar(cliente, Dinero.Cero, FormaPago.Efectivo, 1, null, Ahora, [cuenta], new Folio(SerieFolio.Abono, 8)).EsFalla);
        Assert.True(Abono.Registrar(cliente, P(10m), FormaPago.Credito, 1, null, Ahora, [cuenta], new Folio(SerieFolio.Abono, 9)).EsFalla);
    }

    // ---------- Prototipo: cuenta de Taquería Don Beto ----------

    [Fact]
    public void Prototipo_CuentaDonBeto_SaldoYEstados()
    {
        var cliente = Cliente(limite: 5000m, plazoDias: 7);
        var t0101 = CuentaACredito(cliente, 1420m, folio: 101, new DateTime(2026, 10, 25, 18, 0, 0, DateTimeKind.Utc));
        Abono.Registrar(cliente, P(1000m), FormaPago.Efectivo, 1, null, new DateTime(2026, 10, 30, 18, 0, 0, DateTimeKind.Utc), [t0101], new Folio(SerieFolio.Abono, 10));
        var t0110 = CuentaACredito(cliente, 1850m, folio: 110, new DateTime(2026, 10, 31, 18, 0, 0, DateTimeKind.Utc));

        Assert.Equal(P(420m), t0101.Saldo);
        Assert.Equal(new DateOnly(2026, 11, 1), t0101.Vencimiento);
        Assert.Equal(new DateOnly(2026, 11, 7), t0110.Vencimiento);
        Assert.Equal(P(2270m), t0101.Saldo + t0110.Saldo);

        var hoy = new DateOnly(2026, 11, 5);
        Assert.Equal(EstadoCuenta.Vencida, t0101.Clasificar(hoy, 3));
        Assert.Equal(EstadoCuenta.PorVencer, t0110.Clasificar(hoy, 3));
    }
}
