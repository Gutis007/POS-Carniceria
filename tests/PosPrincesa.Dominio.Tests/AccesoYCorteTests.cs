using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Reglas;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

public class AccesoYCorteTests
{
    [Theory]
    [InlineData("1234", true)]
    [InlineData("0000", true)]
    [InlineData("123", false)]
    [InlineData("12345", false)]
    [InlineData("12a4", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Pin_SonCuatroNumeros(string? pin, bool valido)
    {
        Assert.Equal(valido, ValidadorPin.Validar(pin).EsExito);
    }

    [Fact]
    public void Pin_Nuevo_DebeCoincidirConSuConfirmacion()
    {
        Assert.True(ValidadorPin.ValidarNuevo("1234", "1234").EsExito);
        Assert.True(ValidadorPin.ValidarNuevo("1234", "1243").EsFalla);
    }

    [Fact]
    public void P10_CorteQueNoCuadra_PideMotivo()
    {
        var turno = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;

        var sinMotivo = turno.Cerrar(P(5610m), P(5560m), "  ", Ahora);

        Assert.True(sinMotivo.EsFalla);
        Assert.Equal("Faltan $50.00. Escribe qué pasó antes de cerrar el turno.", sinMotivo.MensajeError);
        Assert.True(turno.EstaAbierto);

        Assert.True(turno.Cerrar(P(5610m), P(5560m), "Cambio mal dado a un cliente", Ahora).EsExito);
    }

    [Fact]
    public void P10_CorteQueSobra_TambienPideMotivo()
    {
        var turno = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;
        Assert.Contains("Sobran $20.00", turno.Cerrar(P(500m), P(520m), null, Ahora).MensajeError);
    }

    [Fact]
    public void P10_CorteQueCuadra_NoPideMotivo()
    {
        var turno = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;
        Assert.True(turno.Cerrar(P(500m), P(500m), null, Ahora).EsExito);
        Assert.Null(turno.Motivo);
    }
}
