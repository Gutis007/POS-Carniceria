using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

public class SemillaDominioTests
{
    [Fact]
    public void D21_ProductoDePlantilla_NaceSinPrecioYDesactivado_YNoSeActivaSinPrecio()
    {
        var cecina = Producto.CrearSinPrecio("Cecina", 1, UnidadVenta.Kilo).Valor;

        Assert.False(cecina.Activo);
        Assert.False(cecina.TienePrecio);
        Assert.True(cecina.Activar().EsFalla);

        cecina.CambiarPrecio(P(240m), usuarioId: 1, Ahora);
        Assert.True(cecina.Activar().EsExito);
    }

    [Fact]
    public void DuenoInicial_FijaSuPinUnaSolaVez()
    {
        var dueno = Usuario.CrearDuenoInicial();

        Assert.Equal(Rol.Dueno, dueno.Rol);
        Assert.False(dueno.TienePin);
        Assert.True(dueno.FijarPinInicial("hash").EsExito);
        Assert.True(dueno.FijarPinInicial("otro").EsFalla);
        Assert.Equal("hash", dueno.HashPin);
    }
}
