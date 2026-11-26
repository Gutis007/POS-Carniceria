using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

/// <summary>D-100: código de barras solo en productos por pieza.</summary>
public class CodigoBarrasTests
{
    private static Producto Salchicha() => Producto.Crear("Salchicha pavo 500 g", 1, UnidadVenta.Pieza, Dinero.Pesos(45m)).Valor;

    [Theory]
    [InlineData("7501234567890", true)]
    [InlineData("ABC-123", true)]
    [InlineData("123", false)]
    [InlineData("75 01", false)]
    [InlineData("75012ñ", false)]
    public void D100_Validar_DeCuatroA48SinEspacios(string codigo, bool valido)
    {
        Assert.Equal(valido, ValidadorCodigoBarras.Validar(codigo).EsExito);
    }

    [Fact]
    public void D100_SoloPorPieza_YSeQuitaConVacio()
    {
        var bistec = Producto.Crear("Bistec", 1, UnidadVenta.Kilo, Dinero.Pesos(185m)).Valor;
        Assert.True(bistec.AsignarCodigoBarras("7501234567890").EsFalla);

        var salchicha = Salchicha();
        Assert.True(salchicha.AsignarCodigoBarras(" 7501234567890 ").EsExito);
        Assert.Equal("7501234567890", salchicha.CodigoBarras);
        Assert.True(salchicha.AsignarCodigoBarras("  ").EsExito);
        Assert.Null(salchicha.CodigoBarras);
    }

    [Fact]
    public void D100_ConCodigo_NoPasaAKilo()
    {
        var salchicha = Salchicha();
        salchicha.AsignarCodigoBarras("7501234567890");
        Assert.Equal("producto.codigo-barras-kilo", salchicha.CambiarUnidad(UnidadVenta.Kilo).Errores[0].Codigo);
        Assert.Equal(UnidadVenta.Pieza, salchicha.Unidad);
    }
}
