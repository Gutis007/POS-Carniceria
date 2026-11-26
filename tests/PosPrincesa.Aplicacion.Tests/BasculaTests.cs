using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>D-111: báscula por puerto serie (versión 2).</summary>
public sealed class BasculaTests : IDisposable
{
    private readonly Entorno _entorno = new();

    public BasculaTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        contexto.Usuarios.Add(ana);
        contexto.SaveChanges();
        DuenoId = dueno.Id;
        AnaId = ana.Id;
        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    public void Dispose() => _entorno.Dispose();

    [Fact]
    public async Task D111_Configurar_SoloDueno_VelocidadDeLaLista_YQuedaEnLaBitacora()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var pantalla = (await op.Bascula.PantallaAsync()).Valor;
            Assert.Equal((null, 9600, null), (pantalla.Puerto, pantalla.Baudios, pantalla.Comando));
            Assert.Equal(["COM1", "COM3"], pantalla.Puertos);

            Assert.Equal("bascula.velocidad", (await op.Bascula.GuardarAsync("COM3", 1234, null)).Errores[0].Codigo);
            Assert.True((await op.Bascula.GuardarAsync("COM3", 4800, "P\\r")).EsExito);
        }

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Solo el dueño configura la báscula.", (await op.Bascula.GuardarAsync(null, 9600, null)).MensajeError);
            Assert.True((await op.Bascula.ProbarAsync("COM3", 9600, null)).EsFalla);
        }

        using var leer = _entorno.NuevaOperacion();
        var registro = await leer.Contexto.Bitacora.SingleAsync(b => b.Accion == AccionBitacora.AjustesCambiados);
        Assert.Equal("Báscula: sin báscula → COM3, 4800, comando P\\r", registro.Detalle);
    }

    [Fact]
    public async Task D111_Leer_LoHaceCualquieraConSesion()
    {
        _entorno.Bascula.Lectura = new LecturaPeso(true, 1.25m, true, null);
        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal(1.25m, (await op.Bascula.LeerAsync()).Kilos);
        }

        _entorno.Sesion.Cerrar();
        using var sinSesion = _entorno.NuevaOperacion();
        Assert.Null((await sinSesion.Bascula.LeerAsync()).Kilos);
    }

    [Fact]
    public async Task D111_Probar_ConLosDatosSinGuardar()
    {
        _entorno.Bascula.Lectura = new LecturaPeso(true, 0.75m, false, null);
        using var op = _entorno.NuevaOperacion();
        Assert.Equal("bascula.sin-puerto", (await op.Bascula.ProbarAsync(" ", 9600, null)).Errores[0].Codigo);

        var prueba = await op.Bascula.ProbarAsync("COM1", 19200, "\\x05");
        Assert.Equal(0.75m, prueba.Valor.Kilos);
        Assert.Equal(("COM1", 19200, "\\x05"), _entorno.Bascula.UltimaPrueba);
        Assert.Null((await op.Bascula.PantallaAsync()).Valor.Puerto); // Probar no guarda.
    }
}
