using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Dominio.Tests;

/// <summary>D-96 y D-108: tamaño de la interfaz que elige el Dueño en Ajustes.</summary>
public class EscalaInterfazTests
{
    [Fact]
    public void D108_Opciones_De70A200()
    {
        Assert.Equal([70, 75, 80, 85, 90, 95, 100, 105, 110, 125, 150, 175, 200], EscalaInterfaz.Opciones);
    }

    [Theory]
    [InlineData(70, true)]
    [InlineData(105, true)]
    [InlineData(150, true)]
    [InlineData(200, true)]
    [InlineData(65, false)]
    [InlineData(92, false)]
    [InlineData(120, false)]
    [InlineData(225, false)]
    [InlineData(0, false)]
    public void D108_SoloValoresDeLaLista(int porcentaje, bool valido)
    {
        Assert.Equal(valido, EscalaInterfaz.EsValida(porcentaje));
    }

    // Sin barras de desplazamiento (D-107): solo los tamaños con los que caben 1340 × 700 sin escalar.
    [Fact]
    public void D108_Pantalla1366x768_LlegaA100()
    {
        Assert.Equal([70, 75, 80, 85, 90, 95, 100], EscalaInterfaz.QueCaben(1366, 768));
    }

    [Fact]
    public void D108_Pantalla1920x1080_LlegaA125()
    {
        Assert.Equal(125, EscalaInterfaz.QueCaben(1920, 1080).Max());
    }

    [Fact]
    public void D108_Pantalla4K_LlegaA200()
    {
        Assert.Equal(200, EscalaInterfaz.QueCaben(3840, 2160).Max());
    }

    [Fact]
    public void D108_PantallaMuyChica_OfreceAlMenosElMasChico()
    {
        Assert.Equal([70], EscalaInterfaz.QueCaben(800, 480));
    }

    [Theory]
    [InlineData(150, 1366, 768, 100)]  // Se eligió en un monitor grande y se abre en uno chico.
    [InlineData(150, 2560, 1440, 150)]
    [InlineData(90, 1366, 768, 90)]
    [InlineData(92, 1366, 768, 90)]    // Guardado inválido: el predeterminado.
    public void D108_AlAbrir_UsaElMasGrandeQueCabe(int guardado, double ancho, double alto, int esperado)
    {
        Assert.Equal(esperado, EscalaInterfaz.ParaPantalla(guardado, ancho, alto));
    }

    [Fact]
    public void Q39_PENDIENTE_CONFIRMAR_Predeterminada90()
    {
        Assert.Equal(90, EscalaInterfaz.Predeterminada);
        Assert.True(EscalaInterfaz.EsValida(EscalaInterfaz.Predeterminada));
    }
}
