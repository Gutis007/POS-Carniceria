using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

/// <summary>D-109: código de barras opcional en cualquier producto, de 1 a 48 caracteres y sin espacios.</summary>
public class CodigoBarrasTests
{
    [Theory]
    [InlineData("7501234567890", true)]
    [InlineData("ABC-123", true)]
    [InlineData("7", true)]
    [InlineData("75 01", false)]
    [InlineData("75012ñ", false)]
    public void D109_Validar_De1A48SinEspacios(string codigo, bool valido)
    {
        Assert.Equal(valido, ValidadorCodigoBarras.Validar(codigo).EsExito);
    }

    [Fact]
    public void D109_Validar_MasDe48_NoSirve()
    {
        Assert.True(ValidadorCodigoBarras.Validar(new string('1', 48)).EsExito);
        Assert.True(ValidadorCodigoBarras.Validar(new string('1', 49)).EsFalla);
    }

    [Theory]
    [InlineData(UnidadVenta.Kilo)]
    [InlineData(UnidadVenta.Pieza)]
    public void D109_CualquierUnidad_YSeQuitaConVacio(UnidadVenta unidad)
    {
        var producto = Producto.Crear("Producto", 1, unidad, Dinero.Pesos(45m)).Valor;
        Assert.True(producto.AsignarCodigoBarras(" 7501234567890 ").EsExito);
        Assert.Equal("7501234567890", producto.CodigoBarras);
        Assert.True(producto.AsignarCodigoBarras("  ").EsExito);
        Assert.Null(producto.CodigoBarras);
    }

    [Fact]
    public void D109_ConCodigo_SiPuedeCambiarDeUnidad()
    {
        var salchicha = Producto.Crear("Salchicha pavo 500 g", 1, UnidadVenta.Pieza, Dinero.Pesos(45m)).Valor;
        salchicha.AsignarCodigoBarras("7501234567890");
        Assert.True(salchicha.CambiarUnidad(UnidadVenta.Kilo).EsExito);
        Assert.Equal("7501234567890", salchicha.CodigoBarras);
    }
}
