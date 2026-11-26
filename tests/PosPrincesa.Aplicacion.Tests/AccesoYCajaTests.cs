using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

public sealed class AccesoYCajaTests : IDisposable
{
    private readonly Entorno _entorno = new();

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private int IdDueno()
    {
        using var contexto = _entorno.NuevoContexto();
        return contexto.Usuarios.Single(u => u.Rol == Rol.Dueno).Id;
    }

    private int CrearCajero(string nombre, string pin)
    {
        using var contexto = _entorno.NuevoContexto();
        var cajero = Usuario.Crear(nombre, Rol.Cajero, ProtectorPin.Proteger(pin)).Valor;
        contexto.Usuarios.Add(cajero);
        contexto.SaveChanges();
        return cajero.Id;
    }

    private async Task EntrarAsync(int usuarioId, string pin)
    {
        using var op = _entorno.NuevaOperacion();
        var sesion = await op.Usuarios.IniciarSesionAsync(usuarioId, pin);
        Assert.True(sesion.EsExito, sesion.MensajeError);
    }

    [Fact]
    public void ProtectorPin_NoGuardaElPinEnTexto_YLoVerifica()
    {
        var guardado = ProtectorPin.Proteger("1234");

        Assert.DoesNotContain("1234", guardado);
        Assert.StartsWith("pbkdf2-sha256$100000$", guardado);
        Assert.True(ProtectorPin.Verificar("1234", guardado));
        Assert.False(ProtectorPin.Verificar("1235", guardado));
        Assert.NotEqual(guardado, ProtectorPin.Proteger("1234")); // Sal distinta cada vez.
    }

    [Fact]
    public async Task RF01_PrimerIngreso_DuenoCreaSuPinYEntra()
    {
        var dueno = IdDueno();

        using (var op = _entorno.NuevaOperacion())
        {
            var datos = await op.Usuarios.DatosAccesoAsync();
            Assert.Equal("Carnicería Princesa", datos.NombreNegocio);
            Assert.False(Assert.Single(datos.Usuarios).TienePin);

            Assert.True((await op.Usuarios.IniciarSesionAsync(dueno, "1234")).EsFalla);
            Assert.True((await op.Usuarios.CrearPinInicialAsync(dueno, "Don Chuy", "1234", "4321")).EsFalla);
            Assert.True((await op.Usuarios.CrearPinInicialAsync(dueno, "Don Chuy", "1234", "1234")).EsExito);
        }

        using (var op = _entorno.NuevaOperacion())
        {
            var sesion = await op.Usuarios.IniciarSesionAsync(dueno, "1234");
            Assert.True(sesion.EsExito);
            Assert.Null(sesion.Valor.TurnoAbierto);
            Assert.Equal(dueno, _entorno.Sesion.UsuarioId);

            // El PIN ya fijado no se cambia por esta vía (se restablece con el Dueño, P-06).
            Assert.True((await op.Usuarios.CrearPinInicialAsync(dueno, "Don Chuy", "9999", "9999")).EsFalla);
        }
    }

    [Fact]
    public async Task D44_PrimerIngreso_DuenoEscribeSuNombre()
    {
        var dueno = IdDueno();
        CrearCajero("Ana", "1111");

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Escribe tu nombre.", (await op.Usuarios.CrearPinInicialAsync(dueno, "  ", "1234", "1234")).MensajeError);
            Assert.Equal(
                "Ya hay un usuario que se llama ana. Escribe otro nombre.",
                (await op.Usuarios.CrearPinInicialAsync(dueno, "ana", "1234", "1234")).MensajeError);
            Assert.True((await op.Usuarios.CrearPinInicialAsync(dueno, " Don Chuy ", "1234", "1234")).EsExito);
        }

        using (var op = _entorno.NuevaOperacion())
        {
            var datos = await op.Usuarios.DatosAccesoAsync();
            Assert.Contains(datos.Usuarios, u => u.Nombre == "Don Chuy" && u.Rol == Rol.Dueno && u.TienePin);
            Assert.Equal("Don Chuy", (await op.Usuarios.IniciarSesionAsync(dueno, "1234")).Valor.Nombre);
        }
    }

    [Fact]
    public async Task RF01_PinIncorrecto_NoIniciaSesion()
    {
        var ana = CrearCajero("Ana", "1111");
        using var op = _entorno.NuevaOperacion();

        var sesion = await op.Usuarios.IniciarSesionAsync(ana, "2222");

        Assert.True(sesion.EsFalla);
        Assert.Equal("El PIN no es correcto. Inténtalo otra vez.", sesion.MensajeError);
        Assert.Null(_entorno.Sesion.UsuarioId);
    }

    [Fact]
    public async Task RF01_ListaDeAcceso_CajerosPrimeroYDuenoAlFinal()
    {
        CrearCajero("Luis", "2222");
        CrearCajero("Ana", "1111");
        using var op = _entorno.NuevaOperacion();

        var datos = await op.Usuarios.DatosAccesoAsync();

        Assert.Equal(["Ana", "Luis", "Dueño"], datos.Usuarios.Select(u => u.Nombre));
    }

    [Fact]
    public async Task Bitacora_RegistraInicioSesionAperturaYCorte()
    {
        var ana = CrearCajero("Ana", "1111");
        await EntrarAsync(ana, "1111");

        using (var op = _entorno.NuevaOperacion())
        {
            await op.Caja.AbrirCajaAsync(P(500m));
        }

        using (var op = _entorno.NuevaOperacion())
        {
            await op.Caja.CerrarTurnoAsync(P(500m), null);
        }

        using var leer = _entorno.NuevoContexto();
        var acciones = await leer.Bitacora.OrderBy(b => b.Id).Select(b => b.Accion).ToListAsync();
        Assert.Equal([AccionBitacora.InicioSesion, AccionBitacora.AperturaCaja, AccionBitacora.CorteCaja], acciones);
        Assert.All(await leer.Bitacora.ToListAsync(), b => Assert.Equal(ana, b.UsuarioId));
    }

    [Fact]
    public async Task RF39_AbrirCaja_UnTurnoAbiertoPorUsuario()
    {
        var ana = CrearCajero("Ana", "1111");
        await EntrarAsync(ana, "1111");

        using (var op = _entorno.NuevaOperacion())
        {
            var turno = await op.Caja.AbrirCajaAsync(P(500m));
            Assert.True(turno.EsExito);
            Assert.Equal(new DateTime(2026, 11, 4, 8, 0, 0), turno.Valor.AperturaLocal);
            Assert.True((await op.Caja.AbrirCajaAsync(P(100m))).EsFalla);
        }

        // Al volver a entrar, el turno sigue abierto: no se pide abrir caja otra vez.
        using (var op = _entorno.NuevaOperacion())
        {
            var sesion = await op.Usuarios.IniciarSesionAsync(ana, "1111");
            Assert.NotNull(sesion.Valor.TurnoAbierto);
            Assert.Equal(P(500m), sesion.Valor.TurnoAbierto!.FondoInicial);
        }
    }

    [Fact]
    public async Task D33_ConElTurnoDeAnaAbierto_LuisNoPuedeAbrirCaja()
    {
        var ana = CrearCajero("Ana", "1111");
        var luis = CrearCajero("Luis", "2222");

        await EntrarAsync(ana, "1111");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Caja.AbrirCajaAsync(P(500m))).EsExito);
        }

        await EntrarAsync(luis, "2222");
        using (var op = _entorno.NuevaOperacion())
        {
            var turno = await op.Caja.AbrirCajaAsync(P(300m));
            Assert.True(turno.EsFalla);
            Assert.Equal(
                "Ana tiene un turno abierto desde las 08:00. Para abrir la caja, Ana tiene que hacer su corte primero.",
                turno.MensajeError);
        }

        // Cuando Ana hace su corte, Luis ya puede abrir.
        await EntrarAsync(ana, "1111");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Caja.CerrarTurnoAsync(P(500m), null)).EsExito);
        }

        await EntrarAsync(luis, "2222");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Caja.AbrirCajaAsync(P(300m))).EsExito);
        }
    }

    [Fact]
    public async Task D43_MontosRapidosDeAbrirCaja_VienenDeLaConfiguracion()
    {
        using (var contexto = _entorno.NuevoContexto())
        {
            contexto.Configuracion.Single().MontoRapido2 = P(800m);
            contexto.SaveChanges();
        }

        using var op = _entorno.NuevaOperacion();
        Assert.Equal([P(500m), P(800m), P(1500m)], await op.Caja.MontosRapidosAsync());
    }

    [Fact]
    public async Task SinSesion_NoSeAbreCajaNiSeHaceCorte()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Caja.AbrirCajaAsync(P(500m))).EsFalla);
        Assert.True((await op.Caja.CorteAsync()).EsFalla);
    }

    [Fact]
    public async Task RF40_CorteDeAna_CalculaEsperadoYCierraLaSesion()
    {
        var ana = CrearCajero("Ana", "1111");
        await EntrarAsync(ana, "1111");
        int turnoId;
        using (var op = _entorno.NuevaOperacion())
        {
            turnoId = (await op.Caja.AbrirCajaAsync(P(500m))).Valor.Id;
        }

        await RegistrarMovimientosDelPrototipoAsync(ana, turnoId);

        using (var op = _entorno.NuevaOperacion())
        {
            var corte = (await op.Caja.CorteAsync()).Valor;
            Assert.Equal(P(6240m), corte.VentasEfectivo);
            Assert.Equal(P(1000m), corte.AbonosEfectivo);
            Assert.Equal(P(1130m), corte.GastosEfectivo);
            Assert.Equal(P(1000m), corte.RetirosDueno);
            Assert.Equal(P(5610m), corte.EfectivoEsperado);
            Assert.Equal(P(1420m), corte.VentasTarjeta);
            Assert.Equal(P(-50m), CajaService.Diferencia(P(5560m), corte.EfectivoEsperado));
        }

        using (var op = _entorno.NuevaOperacion())
        {
            // P-10: si no cuadra, pide motivo y el turno sigue abierto.
            Assert.True((await op.Caja.CerrarTurnoAsync(P(5560m), " ")).EsFalla);
            Assert.NotNull(_entorno.Sesion.UsuarioId);

            var cierre = await op.Caja.CerrarTurnoAsync(P(5560m), "Cambio mal dado a un cliente");
            Assert.True(cierre.EsExito);
            Assert.Equal(P(-50m), cierre.Valor.Diferencia);
            Assert.Null(_entorno.Sesion.UsuarioId); // RF-40: cierra la sesión.
        }

        using var leer = _entorno.NuevoContexto();
        var turno = await leer.TurnosCaja.SingleAsync();
        Assert.False(turno.EstaAbierto);
        Assert.Equal(P(5560m), turno.EfectivoContado);
        Assert.Equal("Cambio mal dado a un cliente", turno.Motivo);
    }

    [Fact]
    public async Task RN17_CadaQuienHaceElCorteDeSuTurno()
    {
        var ana = CrearCajero("Ana", "1111");
        var luis = CrearCajero("Luis", "2222");

        await EntrarAsync(ana, "1111");
        int turnoDeAna;
        using (var op = _entorno.NuevaOperacion())
        {
            turnoDeAna = (await op.Caja.AbrirCajaAsync(P(500m))).Valor.Id;
        }

        // Luis entra en la misma computadora: no ve ni cierra el turno de Ana, ni pidiéndolo por su número.
        await EntrarAsync(luis, "2222");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Caja.CorteAsync()).EsFalla);
            Assert.True((await op.Caja.CerrarTurnoAsync(P(500m), null)).EsFalla);
            Assert.Equal("Solo el Dueño puede hacer el corte del turno de otra persona.", (await op.Caja.CorteAsync(turnoDeAna)).MensajeError);
            Assert.True((await op.Caja.CerrarTurnoAsync(P(500m), null, turnoDeAna)).EsFalla);
        }

        using var leer = _entorno.NuevoContexto();
        Assert.True((await leer.TurnosCaja.SingleAsync()).EstaAbierto);
    }

    [Fact]
    public async Task D38_DuenoHaceElCorteDelTurnoQueAnaDejoAbierto_YSigueEnSesion()
    {
        var ana = CrearCajero("Ana", "1111");
        var dueno = IdDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Usuarios.CrearPinInicialAsync(dueno, "Don Chuy", "1234", "1234");
        }

        await EntrarAsync(ana, "1111");
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Caja.AbrirCajaAsync(P(500m));
        }

        await EntrarAsync(dueno, "1234");
        using (var op = _entorno.NuevaOperacion())
        {
            var abierto = (await op.Caja.TurnoAbiertoEnLaCajaAsync()).Valor;
            Assert.NotNull(abierto);
            Assert.Equal("Ana", abierto!.NombreUsuario);

            var corte = await op.Caja.CorteAsync(abierto.Id);
            Assert.True(corte.EsExito, corte.MensajeError);
            Assert.Equal(P(500m), corte.Valor.EfectivoEsperado);

            // P-10 también aplica: si no cuadra, el Dueño escribe qué pasó.
            Assert.True((await op.Caja.CerrarTurnoAsync(P(450m), null, abierto.Id)).EsFalla);
            var cierre = await op.Caja.CerrarTurnoAsync(P(450m), "Ana se fue sin contar", abierto.Id);
            Assert.True(cierre.EsExito, cierre.MensajeError);
            Assert.False(cierre.Valor.SesionCerrada);
        }

        Assert.Equal(dueno, _entorno.Sesion.UsuarioId);
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Null((await op.Caja.TurnoAbiertoEnLaCajaAsync()).Valor);
            Assert.True((await op.Caja.AbrirCajaAsync(P(800m))).EsExito);
        }

        using var leer = _entorno.NuevoContexto();
        var corteEnBitacora = await leer.Bitacora.SingleAsync(b => b.Accion == AccionBitacora.CorteCaja);
        Assert.Equal(dueno, corteEnBitacora.UsuarioId);
        Assert.StartsWith("Turno de Ana abierto a las 08:00, cerrado por Don Chuy.", corteEnBitacora.Detalle);
    }

    [Fact]
    public async Task D21_PlantillaSoloSeOfreceAlDuenoConCatalogoVacio()
    {
        var ana = CrearCajero("Ana", "1111");
        await EntrarAsync(ana, "1111");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.False(await op.Catalogo.OfrecerPlantillaAsync());
            Assert.True((await op.Catalogo.AplicarPlantillaAsync()).EsFalla);
        }

        var dueno = IdDueno();
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Usuarios.CrearPinInicialAsync(dueno, "Don Chuy", "1234", "1234");
        }

        await EntrarAsync(dueno, "1234");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True(await op.Catalogo.OfrecerPlantillaAsync());
            Assert.False((await op.Catalogo.ObtenerAsync()).PlantillaUsada);
            Assert.True((await op.Catalogo.AplicarPlantillaAsync()).EsExito);
            Assert.False(await op.Catalogo.OfrecerPlantillaAsync());
            Assert.True((await op.Catalogo.ObtenerAsync()).PlantillaUsada); // D-45
        }
    }

    [Theory]
    [InlineData("5560", 5560)]
    [InlineData("5,560.50", 5560.50)]
    [InlineData("$500", 500)]
    [InlineData(" 0 ", 0)]
    public void LectorDinero_LeeMontosComoSeEscriben(string texto, decimal esperado)
    {
        Assert.True(LectorDinero.Intentar(texto, out var monto));
        Assert.Equal(Dinero.Pesos(esperado), monto);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("10.005")]
    public void LectorDinero_RechazaLoQueNoEsMonto(string texto)
    {
        Assert.False(LectorDinero.Intentar(texto, out _));
    }

    /// <summary>Movimientos del corte de Ana del prototipo (pantalla 09).</summary>
    private async Task RegistrarMovimientosDelPrototipoAsync(int ana, int turnoId)
    {
        await using var contexto = _entorno.NuevoContexto();
        var ahora = _entorno.Reloj.AhoraUtc;
        var categoria = Categoria.Crear("Res", 1).Valor;
        contexto.Categorias.Add(categoria);
        await contexto.SaveChangesAsync();
        var producto = Producto.Crear("Bistec", categoria.Id, UnidadVenta.Pieza, P(1m)).Valor;
        contexto.Productos.Add(producto);
        var dueno = await contexto.Usuarios.SingleAsync(u => u.Rol == Rol.Dueno);
        var tipo = await contexto.TiposCliente.FirstAsync();
        var cliente = Cliente.Crear("Taquería Don Beto", tipo.Id).Valor;
        cliente.CambiarCredito(P(5000m), 7);
        contexto.Clientes.Add(cliente);
        await contexto.SaveChangesAsync();

        var folio = 0;
        Venta Vender(decimal total, FormaPago forma)
        {
            var venta = Venta.Iniciar(turnoId, ana, forma == FormaPago.Credito ? cliente.Id : null, null, ahora);
            venta.AgregarRenglon(producto.Id, "Bistec", Cantidad.Crear(1m, UnidadVenta.Pieza, 100m).Valor, P(total));
            venta.Cobrar(new Folio(SerieFolio.Ticket, ++folio), forma, forma == FormaPago.Efectivo ? P(total) : null, cliente, ahora);
            contexto.Ventas.Add(venta);
            return venta;
        }

        Vender(6240m, FormaPago.Efectivo);
        Vender(1420m, FormaPago.Tarjeta);
        Vender(860m, FormaPago.Transferencia);
        var credito = Vender(1875m, FormaPago.Credito);
        var cancelada = Vender(300m, FormaPago.Efectivo);
        cancelada.Cancelar("Error de captura", dueno.Id, ahora);
        await contexto.SaveChangesAsync();

        var cuenta = CuentaPorCobrar.Crear(credito, cliente, new DateOnly(2026, 11, 4));
        contexto.CuentasPorCobrar.Add(cuenta);
        contexto.Abonos.Add(Abono.Registrar(cliente, P(1000m), FormaPago.Efectivo, ana, turnoId, ahora, [cuenta], new Folio(SerieFolio.Abono, 1)).Valor);
        contexto.Gastos.Add(Gasto.Registrar((await contexto.CategoriasGasto.FirstAsync()).Id, P(1130m), FormaPago.Efectivo, ana, turnoId, ahora).Valor);
        contexto.MovimientosEfectivo.Add(MovimientoEfectivo.Registrar(turnoId, TipoMovimientoEfectivo.RetiroDueno, P(1000m), null, dueno.Id, ahora).Valor);
        await contexto.SaveChangesAsync();
    }
}
