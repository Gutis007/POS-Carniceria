using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

public sealed class ReglasDeAperturaDeCajaTests
{
    private static readonly DateTime Apertura = new(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc);

    private static TurnoCaja TurnoDe(int usuarioId) => TurnoCaja.Abrir(usuarioId, Dinero.Pesos(500m), Apertura).Valor;

    [Fact]
    public void D33_SinTurnoAbierto_SePuedeAbrir() =>
        Assert.True(PoliticaCaja.PuedeAbrir(1, null, null, default).EsExito);

    [Fact]
    public void D33_ConTurnoPropioAbierto_NoSeAbreOtro()
    {
        var resultado = PoliticaCaja.PuedeAbrir(1, TurnoDe(1), "Ana", new DateTime(2026, 11, 4, 8, 0, 0));

        Assert.Equal("caja.ya-abierta", Assert.Single(resultado.Errores).Codigo);
    }

    [Fact]
    public void D33_ConTurnoDeOtraPersonaAbierto_NoSeAbreYDiceQuienLoTiene()
    {
        var resultado = PoliticaCaja.PuedeAbrir(2, TurnoDe(1), "Ana", new DateTime(2026, 11, 4, 8, 0, 0));

        Assert.Equal("caja.ocupada", Assert.Single(resultado.Errores).Codigo);
        Assert.Equal(
            "Ana tiene un turno abierto desde las 08:00. Para abrir la caja, Ana tiene que hacer su corte primero.",
            resultado.MensajeError);
    }
}
