using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>
/// Clientes y cuentas por cobrar (paso 7) con los datos del prototipo: Taquería Don Beto debe
/// T-0101 ($420 de $1,420, venció el 1 nov) y T-0110 ($1,850, vence el 7 nov). Hoy es 4 nov.
/// </summary>
public sealed class ClientesTests : IDisposable
{
    private readonly Entorno _entorno = new();

    public ClientesTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        contexto.Usuarios.Add(ana);
        var res = Categoria.Crear("Res", 1).Valor;
        contexto.Categorias.Add(res);
        contexto.SaveChanges();
        DuenoId = dueno.Id;
        AnaId = ana.Id;

        var taqueria = contexto.TiposCliente.Single(t => t.Nombre == "Taquería");
        TaqueriaId = taqueria.Id;
        var bistec = Producto.Crear("Bistec", res.Id, UnidadVenta.Kilo, P(185m)).Valor;
        var cecina = Producto.Crear("Cecina", res.Id, UnidadVenta.Kilo, P(220m)).Valor;
        contexto.Productos.AddRange(bistec, cecina);
        contexto.SaveChanges();
        BistecId = bistec.Id;
        CecinaId = cecina.Id;
        contexto.PreciosLista.Add(new PrecioLista(taqueria.Id, bistec.Id, P(175m)));
        contexto.PreciosLista.Add(new PrecioLista(taqueria.Id, cecina.Id, P(210m)));

        var beto = Cliente.Crear("Taquería Don Beto", taqueria.Id, "312 000 0001").Valor;
        beto.CambiarCredito(P(5000m), 7);
        contexto.Clientes.Add(beto);
        var turno = TurnoCaja.Abrir(ana.Id, P(500m), new DateTime(2026, 10, 1, 14, 0, 0, DateTimeKind.Utc)).Valor;
        contexto.TurnosCaja.Add(turno);
        contexto.SaveChanges();
        BetoId = beto.Id;
        TurnoId = turno.Id;

        _entorno.Sesion.Iniciar(ana.Id, Rol.Cajero, "Ana");
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    private int TaqueriaId { get; }

    private int BistecId { get; }

    private int CecinaId { get; }

    private int BetoId { get; }

    private int TurnoId { get; }

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    // 08:00 en Colima de ese día.
    private static DateTime Dia(int mes, int dia) => new(2026, mes, dia, 14, 0, 0, DateTimeKind.Utc);

    private void ComoDueno() => _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");

    private async Task VenderACreditoAsync(int folio, decimal total, DateTime fechaUtc)
    {
        await using var contexto = _entorno.NuevoContexto();
        var cliente = await contexto.Clientes.SingleAsync(c => c.Id == BetoId);
        var venta = Venta.Iniciar(TurnoId, AnaId, BetoId, TaqueriaId, fechaUtc);
        venta.AgregarRenglon(BistecId, "Bistec", Cantidad.Crear(1m, UnidadVenta.Kilo, 100m).Valor, P(total));
        venta.Cobrar(new Folio(SerieFolio.Ticket, folio), FormaPago.Credito, null, cliente, fechaUtc);
        contexto.Ventas.Add(venta);
        contexto.CuentasPorCobrar.Add(CuentaPorCobrar.Crear(venta, cliente, DateOnly.FromDateTime(fechaUtc.AddHours(-6))));
        await contexto.SaveChangesAsync();
    }

    private async Task AbonarAsync(decimal monto, DateTime fechaUtc, FormaPago forma = FormaPago.Efectivo)
    {
        _entorno.Reloj.AhoraUtc = fechaUtc;
        using var op = _entorno.NuevaOperacion();
        var abono = await op.Cuentas.RegistrarAbonoAsync(BetoId, P(monto), forma);
        Assert.True(abono.EsExito, abono.MensajeError);
    }

    /// <summary>La historia del prototipo, hasta el 4 nov.</summary>
    private async Task HistoriaDelPrototipoAsync()
    {
        await VenderACreditoAsync(88, 960m, Dia(10, 10));
        await AbonarAsync(960m, Dia(10, 17));
        await VenderACreditoAsync(101, 1420m, Dia(10, 25));
        await AbonarAsync(1000m, Dia(10, 30));
        await VenderACreditoAsync(110, 1850m, Dia(10, 31));
        _entorno.Reloj.AhoraUtc = new DateTime(2026, 11, 4, 16, 50, 0, DateTimeKind.Utc); // 4 nov, 10:50.
    }

    [Fact]
    public async Task Prototipo_DetalleDeTaqueriaDonBeto()
    {
        await HistoriaDelPrototipoAsync();
        using var op = _entorno.NuevaOperacion();

        var lista = await op.Clientes.ListaAsync();
        Assert.Equal(P(2270m), Assert.Single(lista.Clientes).Saldo);
        Assert.False(lista.PuedeCambiarCredito); // Ana es cajera (RN-22).

        var detalle = (await op.Clientes.DetalleAsync(BetoId)).Valor;
        Assert.Equal("Lista Taquería", detalle.Lista);
        Assert.Equal(P(2270m), detalle.Saldo);
        Assert.Equal(P(2730m), detalle.Disponible);

        // RN-09: T-0101 venció el 1 nov (3 días de atraso); T-0110 vence el 7 nov (faltan 3 días: al corriente con umbral 3).
        Assert.Collection(
            detalle.Tickets,
            t =>
            {
                Assert.Equal("T-0101", t.Folio.ToString());
                Assert.Equal(P(420m), t.Saldo);
                Assert.Equal(EstadoCuenta.Vencida, t.Estado);
                Assert.Equal(3, t.DiasAtraso);
            },
            t =>
            {
                Assert.Equal("T-0110", t.Folio.ToString());
                Assert.Equal(new DateOnly(2026, 11, 7), t.Vencimiento);
                Assert.Equal(0, t.DiasAtraso);
            });

        var recientes = detalle.MovimientosRecientes;
        Assert.Equal("Venta a crédito", recientes[0].Concepto);
        Assert.Equal(P(1850m), recientes[0].Cargo);
        Assert.Equal("Abono en efectivo (T-0101)", recientes[1].Concepto);
        Assert.Equal("A-0002", recientes[1].Folio); // D-61
        Assert.Equal(P(2270m), recientes[0].Saldo);
    }

    [Fact]
    public async Task RN18_VistaDelAbono_ComoElPrototipo()
    {
        await HistoriaDelPrototipoAsync();
        using var op = _entorno.NuevaOperacion();

        var vista = (await op.Cuentas.VistaAbonoAsync(BetoId, P(1000m))).Valor;

        Assert.Equal(P(2270m), vista.SaldoActual);
        Assert.Equal(P(1270m), vista.NuevoSaldo);
        Assert.Collection(
            vista.Reparto,
            t => Assert.Equal((P(420m), P(420m), P(0m)), (t.Debe, t.SeAbona, t.Queda)),
            t => Assert.Equal((P(1850m), P(580m), P(1270m)), (t.Debe, t.SeAbona, t.Queda)));

        // Sin monto todavía, solo se ve lo que debe.
        var vacia = (await op.Cuentas.VistaAbonoAsync(BetoId, Dinero.Cero)).Valor;
        Assert.All(vacia.Reparto, t => Assert.Equal(Dinero.Cero, t.SeAbona));
    }

    [Fact]
    public async Task RF35_Abono_ReduceElSaldo_QuedaEnBitacora_YCuentaEnElCorte()
    {
        await HistoriaDelPrototipoAsync();
        await AbonarAsync(1000m, new DateTime(2026, 11, 4, 16, 50, 0, DateTimeKind.Utc));

        using var op = _entorno.NuevaOperacion();
        Assert.Equal(P(1270m), (await op.Clientes.DetalleAsync(BetoId)).Valor.Saldo);

        var bitacora = await op.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.Abono).OrderBy(b => b.Id).ToListAsync();
        Assert.Equal("A-0003, Taquería Don Beto: $1,000.00 efectivo a T-0101 ($420.00), T-0110 ($580.00)", bitacora[^1].Detalle); // D-61

        // RN-10: los abonos en efectivo del turno entran al efectivo esperado ($500 + 960 + 1,000 + 1,000).
        Assert.Equal(P(3460m), (await op.Caja.CorteAsync()).Valor.EfectivoEsperado);
    }

    [Fact]
    public async Task D11_AbonoMayorQueElSaldo_QuedaASuFavor()
    {
        await VenderACreditoAsync(1, 300m, Dia(11, 3));
        _entorno.Reloj.AhoraUtc = Dia(11, 4);
        using var op = _entorno.NuevaOperacion();

        var vista = (await op.Cuentas.VistaAbonoAsync(BetoId, P(500m))).Valor;
        Assert.Equal(P(200m), vista.SaldoAFavorGenerado);
        Assert.Equal(P(0m), vista.NuevoSaldo);

        var abono = await op.Cuentas.RegistrarAbonoAsync(BetoId, P(500m), FormaPago.Transferencia);
        Assert.Equal(P(200m), abono.Valor.SaldoAFavorGenerado);
        Assert.Equal(P(200m), (await op.Clientes.DetalleAsync(BetoId)).Valor.SaldoAFavor);
    }

    [Fact]
    public async Task D57_SinTurnoAbierto_NoSeRegistraAbono()
    {
        await VenderACreditoAsync(1, 300m, Dia(11, 3));
        ComoDueno();
        using var op = _entorno.NuevaOperacion();
        var abono = await op.Cuentas.RegistrarAbonoAsync(BetoId, P(100m), FormaPago.Efectivo);
        Assert.Equal("No tienes un turno abierto. Abre la caja para registrar abonos.", abono.MensajeError);
    }

    [Fact]
    public async Task RF38_EstadoDeCuenta_ComoElPrototipo()
    {
        await HistoriaDelPrototipoAsync();
        using var op = _entorno.NuevaOperacion();

        var (desde, hasta) = op.Cuentas.PeriodoPredeterminado();
        Assert.Equal((new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 4)), (desde, hasta)); // D-63

        var estado = (await op.Cuentas.EstadoCuentaAsync(BetoId, desde, hasta)).Valor;
        Assert.Equal(P(0m), estado.SaldoAnterior);
        Assert.Equal(P(4230m), estado.Cargos);
        Assert.Equal(P(1960m), estado.Abonos);
        Assert.Equal(P(2270m), estado.SaldoActual);
        Assert.Equal(5, estado.Movimientos.Count);
        Assert.Equal([P(960m), P(0m), P(1420m), P(420m), P(2270m)], estado.Movimientos.Select(m => m.Saldo));
        Assert.Equal(2, estado.TicketsPendientes.Count);
        Assert.Equal("Taquería (lista taquería)", estado.TipoCliente);
        Assert.Equal("Ana", estado.EmitidoPor);

        // Desde el 20 oct: lo anterior queda como saldo anterior.
        var parcial = (await op.Cuentas.EstadoCuentaAsync(BetoId, new DateOnly(2026, 10, 20), hasta)).Valor;
        Assert.Equal(P(0m), parcial.SaldoAnterior);
        Assert.Equal(P(3270m), parcial.Cargos);
        var tarde = (await op.Cuentas.EstadoCuentaAsync(BetoId, new DateOnly(2026, 10, 26), hasta)).Valor;
        Assert.Equal(P(1420m), tarde.SaldoAnterior);
        Assert.Equal(P(2270m), tarde.SaldoActual);
    }

    [Fact]
    public async Task RF12_RN22_CajeroDaDeAltaYEdita_PeroNoCambiaElCredito()
    {
        int nuevo;
        using (var op = _entorno.NuevaOperacion())
        {
            var alta = await op.Clientes.GuardarAsync(new ClienteEdicion(null, "Fonda La Esquina", TaqueriaId, null, "Paga los viernes", Dinero.Cero, 0));
            Assert.True(alta.EsExito, alta.MensajeError);
            nuevo = alta.Valor;

            var credito = await op.Clientes.GuardarAsync(new ClienteEdicion(nuevo, "Fonda La Esquina", TaqueriaId, null, null, P(1000m), 7));
            Assert.Equal("Solo el dueño cambia el límite de crédito, el plazo y los precios especiales.", credito.MensajeError);
        }

        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Clientes.GuardarAsync(new ClienteEdicion(nuevo, "Fonda La Esquina", TaqueriaId, "312 000 0002", null, P(1000m), 7))).EsExito);
            var detalle = (await op.Clientes.DetalleAsync(nuevo)).Valor;
            Assert.Equal(P(1000m), detalle.LimiteCredito);
            Assert.Equal("312 000 0002", detalle.Telefono);
        }

        using var leer = _entorno.NuevoContexto();
        var acciones = await leer.Bitacora.OrderBy(b => b.Id).Select(b => b.Accion).ToListAsync();
        Assert.Equal([AccionBitacora.ClienteAlta, AccionBitacora.ClienteEdicion, AccionBitacora.CambioCredito], acciones);
    }

    [Fact]
    public async Task RN20_Baja_SoloSinSaldo_SoloElDueno_YSeReactiva()
    {
        await VenderACreditoAsync(1, 300m, Dia(11, 3));

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Solo el dueño da de baja o reactiva clientes.", (await op.Clientes.DarDeBajaAsync(BetoId, null)).MensajeError);
        }

        ComoDueno();
        _entorno.Reloj.AhoraUtc = Dia(11, 4);
        using (var op = _entorno.NuevaOperacion())
        {
            var revision = (await op.Clientes.RevisarBajaAsync(BetoId)).Valor;
            Assert.False(revision.SePuede);
            Assert.Equal(P(300m), revision.Saldo);
            Assert.True((await op.Clientes.DarDeBajaAsync(BetoId, "Cerró")).EsFalla);
        }

        // Paga lo que debe (lo registra Ana en su turno) y ya se puede dar de baja.
        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        await AbonarAsync(300m, Dia(11, 4));
        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Clientes.RevisarBajaAsync(BetoId)).Valor.SePuede);
            Assert.True((await op.Clientes.DarDeBajaAsync(BetoId, " Cerró su negocio ")).EsExito);

            Assert.Empty((await op.Clientes.ListaAsync()).Clientes);
            var baja = Assert.Single(await op.Clientes.DadosDeBajaAsync());
            Assert.Equal(("Cerró su negocio", "Don Chuy", new DateTime(2026, 11, 4, 8, 0, 0)), (baja.Motivo, baja.PorQuien, baja.FechaBajaLocal));

            // RN-20: ya no aparece para vender.
            Assert.DoesNotContain(await op.Ventas.OpcionesClienteAsync(), o => o.ClienteId == BetoId);

            Assert.True((await op.Clientes.ReactivarAsync(BetoId)).EsExito);
            Assert.Single((await op.Clientes.ListaAsync()).Clientes);
        }
    }

    [Fact]
    public async Task RF14_PrecioEspecial_SoloElDueno_GanaSobreLaLista_YSeQuita()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Clientes.GuardarPrecioEspecialAsync(BetoId, CecinaId, P(200m))).EsFalla);
        }

        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            var productos = (await op.Clientes.ProductosParaPrecioEspecialAsync(BetoId)).Valor;
            var cecina = productos.Single(p => p.ProductoId == CecinaId);
            Assert.Equal((P(220m), P(210m), (Dinero?)null), (cecina.PrecioNormal, cecina.PrecioLista, cecina.PrecioEspecial));

            Assert.True((await op.Clientes.GuardarPrecioEspecialAsync(BetoId, CecinaId, P(200m))).EsExito);
            Assert.True((await op.Clientes.GuardarPrecioEspecialAsync(BetoId, CecinaId, P(205m))).EsExito); // Cambia el existente.

            var especial = Assert.Single((await op.Clientes.DetalleAsync(BetoId)).Valor.PreciosEspeciales);
            Assert.Equal((P(205m), P(210m)), (especial.Precio, especial.PrecioLista));
        }

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Clientes.QuitarPrecioEspecialAsync(BetoId, CecinaId)).EsExito);
            Assert.Empty((await op.Clientes.DetalleAsync(BetoId)).Valor.PreciosEspeciales);
        }

        using var leer = _entorno.NuevoContexto();
        Assert.Equal(3, await leer.Bitacora.CountAsync(b => b.Accion == AccionBitacora.PrecioEspecial));
    }

    [Fact]
    public void RF14_CompararConLaLista_ComoElPrototipo()
    {
        var comparacion = ClienteService.Comparar(P(210m), P(200m));
        Assert.Equal(P(10m), comparacion.Diferencia);
        Assert.Equal(-4.8m, comparacion.Porcentaje);
    }

    [Fact]
    public async Task D62_EstadoDeCuenta_SeGuardaEnPdf()
    {
        await HistoriaDelPrototipoAsync();
        var ruta = Path.Combine(Path.GetTempPath(), $"estado-cuenta-{Guid.NewGuid():N}.pdf");
        try
        {
            using var op = _entorno.NuevaOperacion();
            var (desde, hasta) = op.Cuentas.PeriodoPredeterminado();
            var guardado = await op.Cuentas.GuardarEstadoCuentaPdfAsync(BetoId, desde, hasta, ruta);
            Assert.True(guardado.EsExito, guardado.MensajeError);

            var bytes = await File.ReadAllBytesAsync(ruta);
            Assert.True(bytes.Length > 1000);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
