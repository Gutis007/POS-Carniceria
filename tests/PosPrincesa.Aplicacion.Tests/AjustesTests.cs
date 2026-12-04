using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>Ajustes (paso 11) con el prototipo: Don Chuy (1234), Ana (1111) con turno abierto y Luis (2222).</summary>
public sealed class AjustesTests : IDisposable
{
    private readonly Entorno _entorno = new();

    public AjustesTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        var luis = Usuario.Crear("Luis", Rol.Cajero, ProtectorPin.Proteger("2222")).Valor;
        contexto.Usuarios.AddRange(ana, luis);
        contexto.SaveChanges();
        contexto.TurnosCaja.Add(TurnoCaja.Abrir(ana.Id, Dinero.Pesos(500m), _entorno.Reloj.AhoraUtc).Valor);
        contexto.SaveChanges();
        DuenoId = dueno.Id;
        AnaId = ana.Id;
        LuisId = luis.Id;
        _entorno.Respaldos.AhoraUtc = _entorno.Reloj.AhoraUtc;
        _entorno.Sesion.Iniciar(dueno.Id, Rol.Dueno, "Don Chuy");
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    private int LuisId { get; }

    public void Dispose() => _entorno.Dispose();

    [Fact]
    public async Task Seccion7_ElCajeroNoEntraAAjustes()
    {
        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using var op = _entorno.NuevaOperacion();
        Assert.Equal("Solo el dueño cambia los ajustes.", (await op.Ajustes.PantallaAsync()).MensajeError);
        Assert.True((await op.Usuarios.CrearAsync("Rosa", Rol.Cajero, "5555", "5555")).EsFalla);
        Assert.True((await op.Respaldo.RespaldarEnAsync(@"E:\")).EsFalla);
        Assert.True((await op.Bitacora.ConsultarAsync(new DateOnly(2026, 11, 4), null, CategoriaBitacora.Todo)).EsFalla);
    }

    [Fact]
    public async Task RF67_GuardarReglasTicketYMontosRapidos()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var malo = new AjustesNuevos("Carnicería Princesa", 120m, 3, 100m, [Dinero.Pesos(500m), Dinero.Pesos(1000m), Dinero.Pesos(1500m)], null, null);
            Assert.Equal("El descuento máximo sin autorización va de 0 a 100 %.", (await op.Ajustes.GuardarAsync(malo)).MensajeError);
            Assert.True((await op.Ajustes.GuardarAsync(malo with { LimiteDescuento = 10m, MaximoKg = 100.0005m })).EsFalla);

            var bueno = new AjustesNuevos(" Carnicería Princesa ", 12.5m, 2, 80m, [Dinero.Pesos(200m), Dinero.Pesos(500m), Dinero.Pesos(800m)],
                "Carnicería Princesa · Av. Juárez 10 · Tel. 312 000 0000", "¡Gracias por su compra!");
            Assert.True((await op.Ajustes.GuardarAsync(bueno)).EsExito);
        }

        using var leer = _entorno.NuevaOperacion();
        var registro = Assert.Single(await leer.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.AjustesCambiados).ToListAsync());
        Assert.Contains("Descuento máximo: 10 % → 12.5 %", registro.Detalle); // D-91
        Assert.Contains("Pie del ticket: (vacío) → ¡Gracias por su compra!", registro.Detalle);
        Assert.DoesNotContain("Nombre del negocio", registro.Detalle); // No cambió.
        var a = (await leer.Ajustes.PantallaAsync()).Valor;
        Assert.Equal(("Carnicería Princesa", 12.5m, 2, 80m), (a.NombreNegocio, a.LimiteDescuento, a.UmbralPorVencer, a.MaximoKg));
        Assert.Equal([Dinero.Pesos(200m), Dinero.Pesos(500m), Dinero.Pesos(800m)], a.MontosRapidos);
        Assert.Equal("¡Gracias por su compra!", a.PieTicket);
    }

    [Fact]
    public async Task RF66_Logo_SoloPngOJpgDeHasta2MB()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.Equal("El logo debe ser una imagen PNG o JPG.", (await op.Ajustes.CargarLogoAsync([1, 2, 3, 4, 5, 6, 7, 8, 9])).MensajeError);
        var grande = new byte[AjustesService.TamanoMaximoLogo + 1];
        grande[0] = 0xFF; grande[1] = 0xD8; grande[2] = 0xFF;
        Assert.True((await op.Ajustes.CargarLogoAsync(grande)).EsFalla);

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
        Assert.True((await op.Ajustes.CargarLogoAsync(png)).EsExito);
        Assert.Equal(png, await op.Ajustes.LogoAsync());
    }

    [Fact]
    public async Task D96_Escala_SoloDueno_ValoresDeLaLista_YQuedaEnLaBitacora()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal(90, await op.Ajustes.EscalaAsync());
            Assert.Equal("ajustes.escala", (await op.Ajustes.CambiarEscalaAsync(92)).Errores[0].Codigo);
            Assert.True((await op.Ajustes.CambiarEscalaAsync(85)).EsExito);
            Assert.True((await op.Ajustes.CambiarEscalaAsync(85)).EsExito); // Igual: no se registra otra vez.
        }

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Solo el dueño cambia los ajustes.", (await op.Ajustes.CambiarEscalaAsync(100)).MensajeError);
            Assert.Equal(85, await op.Ajustes.EscalaAsync()); // Se aplica a todos, también al cajero.
        }

        using var leer = _entorno.NuevaOperacion();
        var registro = Assert.Single(await leer.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.AjustesCambiados).ToListAsync());
        Assert.Equal("Tamaño de la pantalla: 90 % → 85 %", registro.Detalle);
    }

    [Fact]
    public async Task D77_Impresora_PideElAnchoDelPapel_YLaPruebaSaleEnEsaImpresora()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.Equal(["POS-80", "Microsoft Print to PDF"], (await op.Ajustes.ImpresorasAsync()).Valor);
        Assert.StartsWith("Elige el ancho del papel", (await op.Ajustes.ElegirImpresoraAsync("POS-80", null)).MensajeError);
        Assert.True((await op.Ajustes.ElegirImpresoraAsync("POS-80", 80)).EsExito);
        Assert.Equal(("POS-80", 80), ((await op.Ajustes.PantallaAsync()).Valor.Impresora, (await op.Ajustes.PantallaAsync()).Valor.AnchoPapelMm));

        Assert.True((await op.Ajustes.ImprimirPruebaAsync()).EsExito);
        Assert.Equal("Prueba de impresión", Assert.Single(_entorno.Impresora.Textos)[0]);
    }

    [Fact]
    public async Task RF03_CrearUsuario_NombreUnico_YQuedaEnLaBitacora()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.StartsWith("Los dos PIN no son iguales", (await op.Usuarios.CrearAsync("Rosa Medina", Rol.Cajero, "5555", "5556")).MensajeError);
            Assert.StartsWith("Ya hay un usuario que se llama ana", (await op.Usuarios.CrearAsync("ana", Rol.Cajero, "5555", "5555")).MensajeError);
            Assert.True((await op.Usuarios.CrearAsync("Rosa Medina", Rol.Cajero, "5555", "5555")).EsExito);
        }

        using var leer = _entorno.NuevaOperacion();
        var lista = await leer.Usuarios.ListaAsync();
        Assert.Contains(lista, u => u.Nombre == "Rosa Medina" && u.Rol == Rol.Cajero && u.Activo);
        Assert.True(Assert.Single(lista, u => u.Nombre == "Don Chuy").EsYo);
        Assert.Contains(await leer.Contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.UsuarioCreado && b.Detalle == "Rosa Medina · Cajero");
    }

    [Fact]
    public async Task P06_RestablecerPin_PideElPinDelDueno()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("El PIN del dueño no es correcto. Escríbelo de nuevo.", (await op.Usuarios.RestablecerPinAsync(AnaId, "4321", "4321", "9999")).MensajeError);
            Assert.True((await op.Usuarios.RestablecerPinAsync(AnaId, "4321", "4321", "1234")).EsExito);
        }

        using var leer = _entorno.NuevaOperacion();
        Assert.True((await leer.Usuarios.IniciarSesionAsync(AnaId, "4321")).EsExito);
        Assert.Contains(await leer.Contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.PinRestablecido && b.Detalle == "Ana" && b.AutorizoId == DuenoId);
    }

    [Fact]
    public async Task P07_D86_Desactivar_NoConTurnoAbierto_NiAUnoMismo_NiAlUltimoDueno()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.Equal("Ana tiene un turno abierto. Pídele que haga su corte antes de desactivarlo.", (await op.Usuarios.DesactivarAsync(AnaId)).MensajeError);
        Assert.Equal("No puedes desactivar tu propio usuario.", (await op.Usuarios.DesactivarAsync(DuenoId)).MensajeError);

        Assert.True((await op.Usuarios.DesactivarAsync(LuisId)).EsExito);
        Assert.StartsWith("Ese usuario ya no está activo", (await op.Usuarios.IniciarSesionAsync(LuisId, "2222")).MensajeError);
        Assert.True((await op.Usuarios.ReactivarAsync(LuisId)).EsExito);
        Assert.True((await op.Usuarios.IniciarSesionAsync(LuisId, "2222")).EsExito);
    }

    [Fact]
    public async Task D86_CambiarMiPin_PideElActual()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.Equal("Tu PIN actual no es correcto.", (await op.Usuarios.CambiarMiPinAsync("0000", "6789", "6789")).MensajeError);
        Assert.True((await op.Usuarios.CambiarMiPinAsync("1234", "6789", "6789")).EsExito);
        Assert.True((await op.Usuarios.IniciarSesionAsync(DuenoId, "6789")).EsExito);
    }

    [Fact]
    public async Task D99_RespaldoAlHacerElCorte_TambienElCajero_SinPisarElDelDia()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.NotNull((await op.Respaldo.AutomaticoDelDiaAsync()).Valor);
        }

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            var corte = await op.Respaldo.DespuesDelCorteAsync();
            Assert.True(corte.EsExito);
            Assert.EndsWith(@"Respaldos\Respaldo_Princesa_2026-11-04_0800_corte.db", corte.Valor.Ruta);
        }

        Assert.Equal(2, _entorno.Respaldos.Archivos.Count);
        using var leer = _entorno.NuevaOperacion();
        var registro = await leer.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.Respaldo).OrderBy(b => b.Id).LastAsync();
        Assert.StartsWith("Automático al hacer el corte", registro.Detalle);
        Assert.Equal(AnaId, registro.UsuarioId);
    }

    [Fact]
    public void RF68_RNF27_QueDatosGuarda_DiceQueDondeYQuien_SinPrometerOcultarNada()
    {
        // Se lee antes de iniciar sesión, es decir, antes de la primera captura (RNF-27).
        _entorno.Sesion.Cerrar();
        using var op = _entorno.NuevaOperacion();
        var apartados = op.Respaldo.QueDatosGuarda();

        Assert.Equal(["Qué se guarda", "Dónde se guarda", "Quién los ve", "Cuida la computadora"], apartados.Select(a => a.Titulo));
        var texto = string.Join(" ", apartados.SelectMany(a => a.Puntos));
        Assert.Contains(@"C:\Datos\datos.db", texto, StringComparison.Ordinal);
        Assert.Contains(@"C:\Datos\Respaldos", texto, StringComparison.Ordinal);
        Assert.Contains("no se conecta a internet", texto, StringComparison.Ordinal);
        Assert.Contains("no está cifrado", texto, StringComparison.Ordinal);

        // RF-68: no promete ocultar información a ninguna autoridad.
        foreach (var palabra in new[] { "autoridad", "SAT", "Hacienda", "ocult", "secreto", "nadie más" })
        {
            Assert.DoesNotContain(palabra, texto, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task D87_RespaldoAutomatico_UnoPorDia()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var primero = await op.Respaldo.AutomaticoDelDiaAsync();
            Assert.EndsWith(@"Respaldos\Respaldo_Princesa_2026-11-04_0800.db", primero.Valor!.Ruta);
            Assert.Null((await op.Respaldo.AutomaticoDelDiaAsync()).Valor); // Ya hay uno de hoy.
        }

        _entorno.Reloj.AhoraUtc = _entorno.Reloj.AhoraUtc.AddDays(1);
        _entorno.Respaldos.AhoraUtc = _entorno.Reloj.AhoraUtc;
        using var op2 = _entorno.NuevaOperacion();
        Assert.NotNull((await op2.Respaldo.AutomaticoDelDiaAsync()).Valor);
        Assert.Equal(2, _entorno.Respaldos.Archivos.Count); // No se borra ninguno.
        Assert.Equal(new DateTime(2026, 11, 5, 8, 0, 0), (await op2.Respaldo.EstadoAsync()).UltimoAutomaticoLocal);
    }

    [Fact]
    public async Task RF65_RespaldoEnMemoria_YRestaurar_P08_GuardaLoActualAntes()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.StartsWith("Esa es la carpeta de los respaldos automáticos", (await op.Respaldo.RespaldarEnAsync(@"C:\Datos\Respaldos")).MensajeError);
            var hecho = (await op.Respaldo.RespaldarEnAsync(@"E:\")).Valor;
            Assert.Equal(("Respaldo_Princesa_2026-11-04_0800.db", @"E:\"), (hecho.Archivo, hecho.Carpeta));
            Assert.Equal(new DateTime(2026, 11, 4, 8, 0, 0), (await op.Respaldo.EstadoAsync()).UltimoExternoLocal);
        }

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("El PIN del dueño no es correcto. Escríbelo de nuevo.", (await op.Respaldo.RestaurarAsync(@"E:\Respaldo_Princesa_2026-11-04_0800.db", "0000")).MensajeError);
            Assert.Empty(_entorno.Respaldos.Restaurados);

            var restaurado = await op.Respaldo.RestaurarAsync(@"E:\Respaldo_Princesa_2026-11-04_0800.db", "1234");
            Assert.True(restaurado.EsExito, restaurado.MensajeError);
            Assert.StartsWith("Antes_de_restaurar_", restaurado.Valor);
            Assert.Contains(_entorno.Respaldos.Archivos, a => a.Ruta.EndsWith(restaurado.Valor, StringComparison.Ordinal)); // P-08
            Assert.Equal([@"E:\Respaldo_Princesa_2026-11-04_0800.db"], _entorno.Respaldos.Restaurados);
        }

        using var despues = _entorno.NuevaOperacion();
        await despues.Respaldo.RegistrarRestauracionAsync("Don Chuy restauró Respaldo_Princesa_2026-11-04_0800.db");
        var bitacora = await despues.Contexto.Bitacora.ToListAsync();
        Assert.Contains(bitacora, b => b.Accion == AccionBitacora.Respaldo && b.Detalle.StartsWith(@"En E:\", StringComparison.Ordinal));
        Assert.Contains(bitacora, b => b.Accion == AccionBitacora.Restauracion && b.UsuarioId == null);
    }

    [Fact]
    public async Task RF04_Bitacora_FiltrosPorDiaUsuarioYCategoria()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Usuarios.CrearAsync("Rosa Medina", Rol.Cajero, "5555", "5555")).EsExito);
            Assert.True((await op.Respaldo.RespaldarEnAsync(@"E:\")).EsExito);
        }

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Autorizacion.AutorizarAsync("0000", AccionBitacora.DescuentoRechazado, "T-0123 · 15 %");
        }

        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");
        using var leer = _entorno.NuevaOperacion();
        var hoy = new DateOnly(2026, 11, 4);
        var todo = (await leer.Bitacora.ConsultarAsync(hoy, null, CategoriaBitacora.Todo)).Valor;
        Assert.Equal(3, todo.Count);
        Assert.Equal(AccionBitacora.DescuentoRechazado, todo[0].Accion); // Primero lo más reciente.
        Assert.True(todo[0].Rechazo);

        Assert.Equal(2, (await leer.Bitacora.ConsultarAsync(hoy, DuenoId, CategoriaBitacora.Todo)).Valor.Count);
        Assert.Equal([AccionBitacora.Respaldo, AccionBitacora.UsuarioCreado],
            (await leer.Bitacora.ConsultarAsync(hoy, null, CategoriaBitacora.UsuariosYRespaldo)).Valor.Select(r => r.Accion));
        Assert.Empty((await leer.Bitacora.ConsultarAsync(hoy.AddDays(-1), null, CategoriaBitacora.Todo)).Valor);
    }

    [Fact]
    public async Task D115_AcomodoDelTicket_SoloDueno_SeGuarda_YQuedaEnLaBitacora()
    {
        var nuevo = DisenoTicket.Predeterminado.Mover(SeccionTicket.Pie, -1) with { MostrarCliente = false, TotalGrande = false };

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Solo el dueño cambia los ajustes.", (await op.Ajustes.GuardarDisenoTicketAsync(nuevo)).MensajeError);
        }

        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Ajustes.GuardarDisenoTicketAsync(nuevo)).EsExito);
            Assert.True((await op.Ajustes.GuardarDisenoTicketAsync(nuevo)).EsExito); // Sin cambios: no se anota otra vez.
        }

        using var leer = _entorno.NuevaOperacion();
        Assert.Equal(nuevo, (await leer.Ajustes.PantallaAsync()).Valor.DisenoTicket);
        var registro = Assert.Single(await leer.Contexto.Bitacora.Where(b => b.Accion == AccionBitacora.AjustesCambiados).ToListAsync());
        Assert.StartsWith("Acomodo del ticket: orden Encabezado, Datos de la venta, Productos, Totales y pago, Pie; imprime todos los datos", registro.Detalle);
        Assert.Contains("→ orden Encabezado, Datos de la venta, Productos, Pie, Totales y pago; sin cliente; nombre grande; TOTAL normal", registro.Detalle);
    }
}
