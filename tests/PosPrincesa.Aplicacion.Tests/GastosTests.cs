using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>
/// Gastos (paso 9) con el prototipo: Ana registra compra de carne $950 y hielo $180 en efectivo; Don Chuy,
/// empaques $320 por transferencia. Total de hoy $1,450, de la caja $1,130. Hoy es 4 nov, 08:00.
/// </summary>
public sealed class GastosTests : IDisposable
{
    private readonly Entorno _entorno = new();

    public GastosTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        contexto.Usuarios.Add(ana);
        contexto.SaveChanges();
        contexto.TurnosCaja.Add(TurnoCaja.Abrir(ana.Id, P(500m), _entorno.Reloj.AhoraUtc).Valor);
        contexto.SaveChanges();
        DuenoId = dueno.Id;
        AnaId = ana.Id;
        Categoria = contexto.CategoriasGasto.ToDictionary(c => c.Nombre, c => c.Id);
        _entorno.Sesion.Iniciar(ana.Id, Rol.Cajero, "Ana");
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    private Dictionary<string, int> Categoria { get; }

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private void ComoDueno() => _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");

    private void ComoAna() => _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");

    private async Task GastosDelPrototipoAsync()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Gastos.RegistrarAsync(new GastoNuevo(Categoria["Compra de carne"], P(950m), FormaPago.Efectivo, "Ganadería El Mezquite", null, "Media canal de cerdo"))).EsExito);
            Assert.True((await op.Gastos.RegistrarAsync(new GastoNuevo(Categoria["Hielo y refrigeración"], P(180m), FormaPago.Efectivo, null, null, null))).EsExito);
        }

        // Don Chuy entra sin vender (D-38) y registra en el turno de Ana, que es el abierto en la caja (D-72).
        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            var empaques = await op.Gastos.RegistrarAsync(new GastoNuevo(Categoria["Empaques"], P(320m), FormaPago.Transferencia, null, null, null));
            Assert.True(empaques.EsExito, empaques.MensajeError);
        }

        ComoAna();
    }

    [Fact]
    public async Task Prototipo_GastosDeHoy_TotalYEfectivoDeLaCaja()
    {
        await GastosDelPrototipoAsync();
        using var op = _entorno.NuevaOperacion();
        var pantalla = await op.Gastos.PantallaAsync();

        Assert.Equal(9, pantalla.Categorias.Count); // RF-44
        Assert.Equal(P(1450m), pantalla.TotalHoy);
        Assert.Equal(P(1130m), pantalla.EfectivoHoy);
        Assert.Equal("Ganadería El Mezquite · Efectivo · Ana", pantalla.GastosHoy[0].Detalle);
        Assert.Equal("Transferencia · Don Chuy", pantalla.GastosHoy[2].Detalle);
        Assert.False(pantalla.PuedeRecurrentesYRetiros);

        // RN-10: solo los gastos en efectivo salen del cajón: $500 − $1,130.
        Assert.Equal(P(-630m), (await op.Caja.CorteAsync()).Valor.EfectivoEsperado);
        Assert.Equal(3, await op.Contexto.Bitacora.CountAsync(b => b.Accion == AccionBitacora.Gasto));
    }

    [Fact]
    public async Task RF47_RF45_ComprobanteYProveedor_SeGuardanConElGasto_YVanALaBitacora()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var registrado = await op.Gastos.RegistrarAsync(new GastoNuevo(
                Categoria["Compra de carne"], P(1250m), FormaPago.Transferencia, "Ganadería El Mezquite", "F-4581", "Dos piernas de cerdo"));
            Assert.True(registrado.EsExito, registrado.MensajeError);
        }

        using var leer = _entorno.NuevaOperacion();
        var gasto = await leer.Contexto.Gastos.SingleAsync();
        Assert.Equal("F-4581", gasto.Comprobante);
        Assert.Equal("Ganadería El Mezquite", gasto.Proveedor);
        var registro = await leer.Contexto.Bitacora.SingleAsync(b => b.Accion == AccionBitacora.Gasto);
        Assert.Equal("Compra de carne, $1,250.00, Transferencia, Ganadería El Mezquite, F-4581, Dos piernas de cerdo", registro.Detalle);
    }

    [Fact]
    public async Task D72_SinTurnoAbiertoEnLaCaja_NoSeRegistraGasto()
    {
        await using (var contexto = _entorno.NuevoContexto())
        {
            var turno = await contexto.TurnosCaja.SingleAsync();
            turno.Cerrar(P(500m), P(500m), null, _entorno.Reloj.AhoraUtc);
            await contexto.SaveChangesAsync();
        }

        using var op = _entorno.NuevaOperacion();
        Assert.Equal(
            "No hay un turno abierto en la caja. Abre la caja para registrar gastos.",
            (await op.Gastos.RegistrarAsync(new GastoNuevo(Categoria["Otros"], P(50m), FormaPago.Efectivo, null, null, null))).MensajeError);
    }

    [Fact]
    public async Task RF46_P05_Recurrentes_SoloElDueno_SeAvisanYSePaganConElMontoReal()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var cajero = await op.Gastos.CrearRecurrenteAsync(new RecurrenteNuevo(
                "Renta del local", Categoria["Renta o cuota del local"], P(3500m), false, FrecuenciaGasto.Mensual, 10, 3, FormaPago.Transferencia, null));
            Assert.Equal("Solo el dueño registra gastos recurrentes, retiros y otros ingresos.", cajero.MensajeError);
        }

        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            var vista = op.Gastos.VistaRecurrente(FrecuenciaGasto.Mensual, 20, 3);
            Assert.Equal((new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 20)), (vista.PrimerAviso, vista.PrimerPago));

            Assert.True((await op.Gastos.CrearRecurrenteAsync(new RecurrenteNuevo(
                "Sueldo de Luis", Categoria["Sueldos"], P(1800m), false, FrecuenciaGasto.Semanal, (int)DayOfWeek.Saturday, 3, FormaPago.Efectivo, null))).EsExito);
            Assert.True((await op.Gastos.CrearRecurrenteAsync(new RecurrenteNuevo(
                "Luz", Categoria["Servicios"], P(1200m), true, FrecuenciaGasto.Mensual, 15, 0, FormaPago.Transferencia, "CFE"))).EsExito);
        }

        using (var op = _entorno.NuevaOperacion())
        {
            var recurrentes = (await op.Gastos.PantallaAsync()).Recurrentes;
            Assert.Equal(["Sueldo de Luis", "Luz"], recurrentes.Select(r => r.Nombre));
            Assert.Equal((3, true), (recurrentes[0].DiasParaPago, recurrentes[0].EnAviso));   // "En 3 días", ya avisa.
            Assert.Equal((11, false), (recurrentes[1].DiasParaPago, recurrentes[1].EnAviso)); // "En 11 días".

            var luz = recurrentes[1];
            Assert.True((await op.Gastos.PagarRecurrenteAsync(luz.Id, P(1347.50m), FormaPago.Transferencia)).EsExito);
        }

        using var leer = _entorno.NuevaOperacion();
        var pantalla = await leer.Gastos.PantallaAsync();
        var gasto = Assert.Single(pantalla.GastosHoy);
        Assert.Equal(("Servicios", P(1347.50m)), (gasto.Categoria, gasto.Monto));
        Assert.Equal(new DateOnly(2026, 12, 15), pantalla.Recurrentes.Single(r => r.Nombre == "Luz").ProximoPago);
    }

    [Fact]
    public async Task RF44_D75_CategoriasDeGasto_SoloElDueno_SeAgreganRenombranYDesactivan()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Solo el dueño cambia las categorías de gasto.", (await op.Gastos.CategoriasParaEditarAsync()).MensajeError);
        }

        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            var todas = (await op.Gastos.CategoriasParaEditarAsync()).Valor;
            Assert.Equal(9, todas.Count);

            var repetida = todas.Append(new CategoriaGastoEdicion(0, "EMPAQUES", true)).ToList();
            Assert.Equal("La categoría \"Empaques\" está dos veces. Cambia uno de los nombres.", (await op.Gastos.GuardarCategoriasAsync(repetida)).MensajeError);
            Assert.True((await op.Gastos.GuardarCategoriasAsync(todas.Select(c => c with { Activa = false }).ToList())).EsFalla);

            var cambios = todas
                .Select(c => c.Nombre == "Transporte" ? c with { Activa = false } : c.Nombre == "Otros" ? c with { Nombre = "Otros gastos" } : c)
                .Append(new CategoriaGastoEdicion(0, "Gas", true))
                .ToList();
            var guardado = await op.Gastos.GuardarCategoriasAsync(cambios);
            Assert.True(guardado.EsExito, guardado.MensajeError);
        }

        using var leer = _entorno.NuevaOperacion();
        var nombres = (await leer.Gastos.PantallaAsync()).Categorias.Select(c => c.Nombre).ToList();
        Assert.DoesNotContain("Transporte", nombres);
        Assert.Contains("Otros gastos", nombres);
        Assert.Equal("Gas", nombres[^1]);
        Assert.Equal(10, (await leer.Gastos.CategoriasParaEditarAsync()).Valor.Count); // La desactivada se conserva.

        // D-91: cada cambio queda en la bitácora.
        var bitacora = await leer.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.CategoriaGasto).Select(b => b.Detalle).ToListAsync();
        Assert.Equal(["Transporte: desactivada", "Otros → Otros gastos", "Nueva: Gas"], bitacora);
    }

    [Fact]
    public async Task RF41_RN14_RetiroYOtroIngreso_SoloElDueno_EnElTurnoDeLaCaja_NoSonGastos()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Gastos.RegistrarMovimientoAsync(TipoMovimientoEfectivo.RetiroDueno, P(1000m), "Gas de la casa")).EsFalla);
        }

        ComoDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Gastos.RegistrarMovimientoAsync(TipoMovimientoEfectivo.RetiroDueno, P(1000m), "Pago del gas de la casa")).EsExito);
            Assert.True((await op.Gastos.RegistrarMovimientoAsync(TipoMovimientoEfectivo.OtroIngreso, P(200m), "Cambio que trajo el dueño")).EsExito);

            var hoy = (await op.Gastos.MovimientosHoyAsync()).Valor;
            Assert.Equal("Turno de Ana desde las 08:00", hoy.Turno);
            Assert.Equal([TipoMovimientoEfectivo.RetiroDueno, TipoMovimientoEfectivo.OtroIngreso], hoy.Movimientos.Select(m => m.Tipo));
            Assert.Empty((await op.Gastos.PantallaAsync()).GastosHoy); // RN-14: no son gastos.
        }

        ComoAna();
        using var leer = _entorno.NuevaOperacion();
        var corte = (await leer.Caja.CorteAsync()).Valor;
        Assert.Equal((P(1000m), P(200m)), (corte.RetirosDueno, corte.OtrosIngresos));
        Assert.Equal(P(-300m), corte.EfectivoEsperado); // RN-10: 500 + 200 − 1,000.
    }
}
