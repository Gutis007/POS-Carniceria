using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

public class ValoresTests
{
    [Theory]
    [InlineData(58.275, 58.28)]
    [InlineData(0.005, 0.01)]
    [InlineData(-0.005, -0.01)]
    [InlineData(10.004, 10.00)]
    public void Dinero_RedondeaAlCentavoConRedondeoComercial(decimal entrada, decimal esperado)
    {
        Assert.Equal(esperado, new Dinero(entrada).Valor);
    }

    [Fact]
    public void Dinero_SeMuestraConSignoDePesosYMiles()
    {
        Assert.Equal("$1,000.00", P(1000m).ToString());
        Assert.Equal("-$50.00", P(-50m).ToString());
    }

    [Fact]
    public void Dinero_SeGuardaYRecuperaEnCentavos()
    {
        Assert.Equal(88325, P(883.25m).Centavos);
        Assert.Equal(P(883.25m), Dinero.DesdeCentavos(88325));
    }

    [Fact]
    public void Cantidad_SeGuardaYRecuperaEnMilesimas()
    {
        var kilos = Kg(1.25m);
        Assert.Equal(1250, kilos.Milesimas);
        Assert.Equal(kilos, Cantidad.DesdeMilesimas(1250, UnidadVenta.Kilo));
        Assert.Equal("1.250 kg", kilos.ToString());
        Assert.Equal("2 pza", Pza(2).ToString());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(10.001)]
    public void Porcentaje_FueraDeRangoODemasiadosDecimales_Falla(decimal valor)
    {
        Assert.True(Porcentaje.Crear(valor).EsFalla);
    }

    [Fact]
    public void Folio_TieneFormatoDeCuatroDigitos()
    {
        Assert.Equal("T-0123", Ticket(123).ToString());
        Assert.Equal("P-0121", FolioPedido(121).ToString());
        Assert.Equal("T-12345", Ticket(12345).ToString());
    }
}
