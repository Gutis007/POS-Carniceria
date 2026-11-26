using PosPrincesa.Infraestructura.Datos;
using PosPrincesa.Infraestructura.Datos.Semilla;
using PosPrincesa.Infraestructura.Peso;

namespace PosPrincesa.Infraestructura.Tests;

/// <summary>D-111: lo que manda una báscula por puerto serie y cómo se entiende (sin la báscula real, Q-41).</summary>
public class BasculaSerialTests
{
    [Theory]
    [InlineData("ST,GS,+  1.250kg", 1.250, true)]
    [InlineData("US,GS,+  1.248kg", 1.248, false)]
    [InlineData("  1,250 kg", 1.250, true)]
    [InlineData("1250 g", 1.250, true)]
    [InlineData("W 2.20 lb", 0.998, true)]
    [InlineData("0.500", 0.500, true)]
    [InlineData("ST,GS,-  0.010kg", -0.010, true)]
    public void D111_Interpretar_FormatosComunes(string renglon, double kilos, bool estable)
    {
        var (leidos, esEstable) = InterpreteBascula.Interpretar(renglon);
        Assert.Equal((decimal)kilos, leidos);
        Assert.Equal(estable, esEstable);
    }

    [Fact]
    public void D111_Interpretar_SinNumero_NoHayPeso()
    {
        Assert.Null(InterpreteBascula.Interpretar("ERROR").Kilos);
    }

    [Theory]
    [InlineData(null, new byte[0])]
    [InlineData("P", new byte[] { 0x50 })]
    [InlineData("P\\r\\n", new byte[] { 0x50, 0x0D, 0x0A })]
    [InlineData("\\x05", new byte[] { 0x05 })]
    public void D111_Comando_ConCaracteresEspeciales(string? comando, byte[] esperado)
    {
        Assert.Equal(esperado, InterpreteBascula.Comando(comando));
    }

    [Fact]
    public async Task D111_SinPuertoEnAjustes_NoHayBascula()
    {
        using var bd = new BaseEnMemoria();
        await using var contexto = bd.NuevoContexto();
        await SemillaBase.AplicarAsync(contexto);
        var fuente = new FuentePesoSerial(new RepositorioConfiguracionEf(contexto), new PuertoDePrueba("ST,GS,+ 1.000kg\r\n"));
        Assert.False((await fuente.LeerAsync()).HayBascula);
    }

    [Fact]
    public async Task D111_ConPuerto_PesaYAvisaLosProblemas()
    {
        using var bd = new BaseEnMemoria();
        await using var contexto = bd.NuevoContexto();
        await SemillaBase.AplicarAsync(contexto);
        var configuracion = new RepositorioConfiguracionEf(contexto);
        (await configuracion.ObtenerAsync()).BasculaPuerto = "COM3";
        await contexto.SaveChangesAsync();

        var puerto = new PuertoDePrueba("ST,GS,+  2.345kg");
        var lectura = await new FuentePesoSerial(configuracion, puerto).LeerAsync();
        Assert.Equal((true, 2.345m, true, (string?)null), (lectura.HayBascula, lectura.Kilos, lectura.Estable, lectura.Problema));
        Assert.Equal(("COM3", 9600), (puerto.Puerto, puerto.Baudios));

        Assert.StartsWith("La báscula no respondió", (await new FuentePesoSerial(configuracion, new PuertoDePrueba(null)).LeerAsync()).Problema);
        Assert.StartsWith("La báscula marca un peso negativo", (await new FuentePesoSerial(configuracion, new PuertoDePrueba("-0.020kg")).LeerAsync()).Problema);
        Assert.StartsWith("No se pudo abrir la báscula en COM3", (await new FuentePesoSerial(configuracion, new PuertoDePrueba(falla: true)).LeerAsync()).Problema);
    }

    private sealed class PuertoDePrueba(string? respuesta = null, bool falla = false) : IPuertoSerial
    {
        public string? Puerto { get; private set; }

        public int Baudios { get; private set; }

        public IReadOnlyList<string> Puertos() => ["COM3"];

        public string? Consultar(string puerto, int baudios, byte[] comando, TimeSpan espera)
        {
            (Puerto, Baudios) = (puerto, baudios);
            return falla ? throw new IOException("El puerto está ocupado.") : respuesta;
        }
    }
}
