using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>
/// Reportes (paso 10). Un día de Ana, miércoles 4 nov a las 08:00:
/// - 2 kg de bistec en efectivo ($370), sin cliente;
/// - 1 kg de bistec a crédito a Taquería Don Beto ($185), con vencimiento el 11 nov;
/// - 2 salchichas con tarjeta ($90), con un descuento del 15 % autorizado por el dueño ($13.50; se cobran $76.50);
/// - un gasto de hielo de $100 en efectivo y un abono de Don Beto de $50 en efectivo;
/// - un corte con fondo de $500 y $800 contados: se esperaban $820, así que faltan $20.
/// </summary>
public sealed class ReportesTests : IDisposable
{
    private readonly Entorno _entorno = new();
    private readonly PeriodoReporte _semana = PeriodoReporte.Del(TipoPeriodo.Semana, new DateOnly(2026, 11, 4));

    public ReportesTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        contexto.Usuarios.Add(ana);
        var res = Categoria.Crear("Res", 1).Valor;
        var salchichoneria = Categoria.Crear("Salchichonería", 2).Valor;
        contexto.Categorias.AddRange(res, salchichoneria);
        contexto.SaveChanges();

        var bistec = Producto.Crear("Bistec", res.Id, UnidadVenta.Kilo, Dinero.Pesos(185m)).Valor;
        var salchicha = Producto.Crear("Salchicha pavo 500 g", salchichoneria.Id, UnidadVenta.Pieza, Dinero.Pesos(45m)).Valor;
        contexto.Productos.AddRange(bistec, salchicha);
        var taqueria = contexto.TiposCliente.Single(t => t.Nombre == "Taquería");
        var beto = Cliente.Crear("Taquería Don Beto", taqueria.Id).Valor;
        beto.CambiarCredito(Dinero.Pesos(5000m), 7);
        contexto.Clientes.Add(beto);
        contexto.TurnosCaja.Add(TurnoCaja.Abrir(ana.Id, Dinero.Pesos(500m), _entorno.Reloj.AhoraUtc).Valor);
        contexto.SaveChanges();

        DuenoId = dueno.Id;
        AnaId = ana.Id;
        BistecId = bistec.Id;
        SalchichaId = salchicha.Id;
        BetoId = beto.Id;
        MostradorId = contexto.TiposCliente.Single(t => t.Nombre == "Mostrador").Id;
        HieloId = contexto.CategoriasGasto.Single(c => c.Nombre == "Hielo y refrigeración").Id;
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    private int BistecId { get; }

    private int SalchichaId { get; }

    private int BetoId { get; }

    private int MostradorId { get; }

    private int HieloId { get; }

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private void ComoDueno() => _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");

    private async Task DiaDeAnaAsync()
    {
        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        await VenderAsync(null, MostradorId, [(BistecId, 2m)], FormaPago.Efectivo, P(370m));
        await VenderAsync(BetoId, null, [(BistecId, 1m)], FormaPago.Credito, null);

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Ventas.NuevaVentaAsync(null, MostradorId)).EsExito);
            Assert.True((await op.Ventas.AgregarProductoAsync(SalchichaId, 2m)).EsExito);
            Assert.True((await op.Autorizacion.AutorizarAsync("9999", AccionBitacora.DescuentoRechazado, "15 %")).EsFalla);
            var autorizo = await op.Autorizacion.AutorizarAsync("1234", AccionBitacora.DescuentoAutorizado, "15 %");
            Assert.True((await op.Ventas.AplicarDescuentoAsync(new SolicitudDescuento(TipoDescuento.Porcentaje, 15m, "Cliente frecuente"), autorizo.Valor)).EsExito);
            Assert.True((await op.Ventas.CobrarAsync(FormaPago.Tarjeta, null, null)).EsExito);
        }

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Gastos.RegistrarAsync(new GastoNuevo(HieloId, P(100m), FormaPago.Efectivo, null, null, null))).EsExito);
            Assert.True((await op.Cuentas.RegistrarAbonoAsync(BetoId, P(50m), FormaPago.Efectivo)).EsExito);
        }

        _entorno.Reloj.AhoraUtc = _entorno.Reloj.AhoraUtc.AddHours(6); // 14:00
        using (var op = _entorno.NuevaOperacion())
        {
            var cierre = await op.Caja.CerrarTurnoAsync(P(800m), "Se dio cambio de más");
            Assert.True(cierre.EsExito, cierre.MensajeError);
        }

        ComoDueno();
    }

    private async Task VenderAsync(int? clienteId, int? tipoId, (int Producto, decimal Cantidad)[] renglones, FormaPago forma, Dinero? recibido)
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Ventas.NuevaVentaAsync(clienteId, tipoId)).EsExito);
        foreach (var (producto, cantidad) in renglones)
        {
            Assert.True((await op.Ventas.AgregarProductoAsync(producto, cantidad)).EsExito);
        }

        var cobro = await op.Ventas.CobrarAsync(forma, recibido, null);
        Assert.True(cobro.EsExito, cobro.MensajeError);
    }

    [Fact]
    public async Task Seccion7_SoloElDuenoVeLosReportes()
    {
        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using var op = _entorno.NuevaOperacion();
        Assert.Equal("Solo el dueño ve los reportes.", (await op.Reportes.VentasAsync(_semana)).MensajeError);
        Assert.True((await op.Reportes.CortesAsync(_semana)).EsFalla);
    }

    [Fact]
    public async Task RN11_RN14_RN15_Ventas_IngresosEgresosYSaldo()
    {
        await DiaDeAnaAsync();
        using var op = _entorno.NuevaOperacion();
        var r = (await op.Reportes.VentasAsync(_semana)).Valor;

        // RN-11: $370 + $76.50 + abono $50. La venta a crédito de $185 no es ingreso.
        Assert.Equal(P(496.50m), r.Ingresos);
        Assert.Equal(P(100m), r.Egresos);
        Assert.Equal(P(396.50m), r.Saldo);
        Assert.Null(r.CambioIngresos); // La semana anterior no tuvo ingresos.

        // RF-57: lunes a domingo; el miércoles es el mejor día y su barra es la más alta.
        Assert.Equal(7, r.Dias.Count);
        var miercoles = Assert.Single(r.Dias, d => d.EsMejorDia);
        Assert.Equal((new DateOnly(2026, 11, 4), 1m), (miercoles.Dia, miercoles.ProporcionIngresos));
        // D-78: hoy es miércoles; jueves a domingo todavía no llegan y no cuentan en el promedio (496.50 / 3).
        Assert.Equal(P(165.50m), r.PromedioIngresos);
        Assert.Equal(new DateOnly(2026, 11, 2), r.PeorDia!.Dia);

        // RF-56: el último corte, con su faltante.
        Assert.Equal(("Ana", P(-20m)), (r.UltimoCorte!.Cajero, r.UltimoCorte.Diferencia));

        // RF-61: el faltante, el descuento sobre el límite.
        Assert.Contains(r.Alertas, a => a.Titulo == "Faltante de caja: −$20.00" && a.Detalle.EndsWith("Qué pasó: Se dio cambio de más"));
        Assert.Contains(r.Alertas, a => a.Titulo == "1 descuento sobre el límite");
    }

    [Fact]
    public async Task D92_Alerta_GastoFueraDeLoHabitual()
    {
        // Hielo de las 4 semanas anteriores: $100 y $140 (promedio $120). El de hoy, $100, no avisa.
        using (var contexto = _entorno.NuevoContexto())
        {
            var turno = contexto.TurnosCaja.Single().Id;
            foreach (var (dias, monto) in new[] { (-10, 100m), (-20, 140m) })
            {
                contexto.Gastos.Add(Gasto.Registrar(HieloId, P(monto), FormaPago.Efectivo, AnaId, turno, _entorno.Reloj.AhoraUtc.AddDays(dias), null, null, null).Valor);
            }

            contexto.Gastos.Add(Gasto.Registrar(HieloId, P(240.01m), FormaPago.Efectivo, AnaId, turno, _entorno.Reloj.AhoraUtc.AddHours(1), null, null, null).Valor);
            contexto.SaveChanges();
        }

        await DiaDeAnaAsync();
        using var op = _entorno.NuevaOperacion();
        var alertas = (await op.Reportes.VentasAsync(_semana)).Valor.Alertas;
        var alerta = Assert.Single(alertas, a => a.Titulo.StartsWith("Gasto fuera de lo habitual", StringComparison.Ordinal));
        Assert.Equal("Gasto fuera de lo habitual: Hielo y refrigeración $240.01", alerta.Titulo);
        Assert.EndsWith("($120.00).", alerta.Detalle);
    }

    [Fact]
    public async Task RF58_Desgloses_IncluyenVentasACredito()
    {
        await DiaDeAnaAsync();
        using var op = _entorno.NuevaOperacion();
        var d = (await op.Reportes.VentasAsync(_semana)).Valor.Desgloses;

        var bistec = d[TipoDesglose.Producto][0];
        Assert.Equal(("Bistec", P(555m), "3.000 kg", 1m), (bistec.Nombre, bistec.Monto, bistec.Detalle, bistec.Proporcion));
        Assert.Equal(("Salchicha pavo 500 g", "2 pza"), (d[TipoDesglose.Producto][1].Nombre, d[TipoDesglose.Producto][1].Detalle));
        Assert.Equal(["Res", "Salchichonería"], d[TipoDesglose.Categoria].Select(b => b.Nombre));

        // Por venta cuenta el total cobrado, con el descuento: $370 + $76.50.
        Assert.Equal(("Mostrador", P(446.50m), "2 ventas"), (d[TipoDesglose.TipoCliente][0].Nombre, d[TipoDesglose.TipoCliente][0].Monto, d[TipoDesglose.TipoCliente][0].Detalle));
        Assert.Contains(d[TipoDesglose.Cliente], b => b.Nombre == "Taquería Don Beto" && b.Monto == P(185m));
        Assert.Equal(("Ana", P(631.50m)), (d[TipoDesglose.Cajero].Single().Nombre, d[TipoDesglose.Cajero].Single().Monto));
        Assert.StartsWith("Ana · mié 4 nov 08:00", d[TipoDesglose.Turno].Single().Nombre);
    }

    [Fact]
    public async Task Pantalla04b_Gastos_RetirosAparte()
    {
        await DiaDeAnaAsync();
        using var op = _entorno.NuevaOperacion();
        var g = (await op.Reportes.GastosAsync(_semana)).Valor;

        Assert.Equal((P(100m), P(100m), Dinero.Cero, Dinero.Cero), (g.Total, g.Efectivo, g.TransferenciaOTarjeta, g.Retiros));
        Assert.Equal(9, g.PorCategoria.Count); // También las que van en $0.00.
        Assert.Equal(("Hielo y refrigeración", 1m), (g.PorCategoria[0].Nombre, g.PorCategoria[0].Proporcion));
        Assert.Equal("Hielo y refrigeración", Assert.Single(g.MasGrandes).Concepto);
    }

    [Fact]
    public async Task Pantalla04c_Cuentas_SaldosDeHoy_YAntiguedad()
    {
        await DiaDeAnaAsync();
        _entorno.Reloj.AhoraUtc = new DateTime(2026, 11, 14, 18, 0, 0, DateTimeKind.Utc); // Sábado 14 nov: 3 días de atraso.
        using var op = _entorno.NuevaOperacion();
        var c = (await op.Reportes.CuentasAsync(_semana)).Valor;

        Assert.Equal((P(135m), P(135m), 1), (c.Total, c.Vencido, c.ClientesVencidos));
        Assert.Equal((P(50m), 1), (c.Cobrado, c.Abonos)); // El abono es de la semana del 4 nov.
        var beto = Assert.Single(c.Clientes);
        Assert.Equal(("Taquería Don Beto", 1, 3, EstadoCuenta.Vencida), (beto.Nombre, beto.Tickets, beto.DiasAtraso, beto.Estado));
        Assert.Equal(P(135m), c.Antiguedad.Single(a => a.Nombre == "Vencido 1 a 7 días").Monto);
        Assert.Equal(["Al corriente", "Por vencer", "Vencido 1 a 7 días", "Vencido más de 7 días"], c.Antiguedad.Select(a => a.Nombre));
    }

    [Fact]
    public async Task RF62_Descuentos_PorCajero_YRechazados()
    {
        await DiaDeAnaAsync();
        using var op = _entorno.NuevaOperacion();
        var d = (await op.Reportes.DescuentosAsync(_semana)).Valor;

        Assert.Equal((P(13.50m), 1, 1, 1), (d.Total, d.Ventas, d.SobreLimite, d.Rechazados));
        var fila = Assert.Single(d.Descuentos);
        Assert.Equal(("Ana", 15.0m, "Cliente frecuente", "Don Chuy", true), (fila.Cajero, fila.Porcentaje, fila.Motivo, fila.Autorizo, fila.SobreLimite));
        Assert.Equal("1 venta, 1 sobre el límite", Assert.Single(d.PorCajero).Detalle);
    }

    [Fact]
    public async Task Pantalla04e_Cortes()
    {
        await DiaDeAnaAsync();
        using var op = _entorno.NuevaOperacion();
        var c = (await op.Reportes.CortesAsync(_semana)).Valor;

        Assert.Equal((1, 0, 1, P(-20m), 0), (c.Cortes, c.Cuadraron, c.Faltantes, c.MontoFaltante, c.Sobrantes));
        var corte = Assert.Single(c.Lista);
        Assert.Equal((P(820m), P(800m), "Se dio cambio de más"), (corte.Esperado, corte.Contado, corte.Motivo));
        Assert.Equal(new TimeOnly(8, 0), TimeOnly.FromDateTime(corte.AperturaLocal));
    }

    [Fact]
    public async Task RF63_ExportarAExcel_EImprimirResumen()
    {
        await DiaDeAnaAsync();
        var ruta = Path.Combine(Path.GetTempPath(), $"reporte-{Guid.NewGuid():N}.xlsx");
        try
        {
            using var op = _entorno.NuevaOperacion();
            foreach (var pestana in Enum.GetValues<PestanaReporte>())
            {
                var exportado = await op.Reportes.ExportarExcelAsync(pestana, _semana, ruta);
                Assert.True(exportado.EsExito, exportado.MensajeError);
                Assert.True(new FileInfo(ruta).Length > 0);
            }

            Assert.True((await op.Reportes.ImprimirAsync(PestanaReporte.Ventas, _semana)).EsExito);
            var lineas = Assert.Single(_entorno.Impresora.Textos);
            Assert.Equal("Reporte de ventas", lineas[0]);
            Assert.Contains("Ingresos:  $496.50", lineas);
            Assert.Contains(CalculadoraIngresos.LeyendaUtilidad, lineas); // RN-15.
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
