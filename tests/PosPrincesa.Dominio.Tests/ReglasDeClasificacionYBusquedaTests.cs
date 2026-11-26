using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Dominio.Tests;

/// <summary>Las fechas de "ahora" vienen fijas, como lo hará un IReloj falso en Aplicación.</summary>
public class ReglasDeClasificacionYBusquedaTests
{
    private static readonly DateTime AhoraLocal = new(2026, 11, 5, 14, 0, 0);

    // ---------- RN-08 ----------

    [Fact]
    public void RN08_EntregaQueYaPaso_EsAtrasado()
    {
        Assert.Equal(ClasificacionPedido.Atrasado, ClasificadorPedido.Clasificar(AhoraLocal.AddDays(-1), AhoraLocal));
    }

    [Fact]
    public void RN08_EntregaDeHoyConHoraPasada_EsAtrasado()
    {
        Assert.Equal(ClasificacionPedido.Atrasado, ClasificadorPedido.Clasificar(AhoraLocal.AddMinutes(-1), AhoraLocal));
    }

    [Fact]
    public void RN08_EntregaDeHoyMasTarde_EsHoy()
    {
        Assert.Equal(ClasificacionPedido.Hoy, ClasificadorPedido.Clasificar(AhoraLocal.AddHours(5), AhoraLocal));
        Assert.Equal(ClasificacionPedido.Hoy, ClasificadorPedido.Clasificar(AhoraLocal, AhoraLocal));
    }

    [Fact]
    public void RN08_EntregaDeManana_EsProximo()
    {
        Assert.Equal(ClasificacionPedido.Proximo, ClasificadorPedido.Clasificar(AhoraLocal.Date.AddDays(1), AhoraLocal));
    }

    // ---------- RN-09 (D-12) ----------

    private static readonly DateOnly Hoy = new(2026, 11, 5);

    [Fact]
    public void RN09_VencimientoEsFechaDeVentaMasPlazo()
    {
        // Prototipo: T-0110 de Taquería Don Beto, plazo de 7 días, vence el 7 nov.
        Assert.Equal(new DateOnly(2026, 11, 7), ClasificadorCuenta.CalcularVencimiento(new DateOnly(2026, 10, 31), 7));
    }

    [Theory]
    [InlineData(-1, EstadoCuenta.Vencida)]
    [InlineData(0, EstadoCuenta.PorVencer)]
    [InlineData(1, EstadoCuenta.PorVencer)]
    [InlineData(2, EstadoCuenta.PorVencer)]
    [InlineData(3, EstadoCuenta.AlCorriente)]
    [InlineData(10, EstadoCuenta.AlCorriente)]
    public void RN09_ClasificacionSegunDiasQueFaltan_ConUmbral3(int diasQueFaltan, EstadoCuenta esperado)
    {
        Assert.Equal(esperado, ClasificadorCuenta.Clasificar(Hoy.AddDays(diasQueFaltan), Hoy, umbralDias: 3));
    }

    // ---------- RN-16 ----------

    [Theory]
    [InlineData("121", "T-0121")]
    [InlineData("t-01", "T-0121")]
    [InlineData("taqueria", "Taquería Don Beto")]
    [InlineData("DON BETO", "Taquería Don Beto")]
    [InlineData("pena", "Cocina Peña")]
    [InlineData("  beto ", "Taquería Don Beto")]
    public void RN16_BuscadorIgnoraMayusculasYAcentosYAceptaParciales(string consulta, string campo)
    {
        Assert.True(BuscadorTexto.Coincide(consulta, campo));
    }

    [Fact]
    public void RN16_BuscadorBuscaEnVariosCamposAlaVez()
    {
        Assert.True(BuscadorTexto.Coincide("121", "Taquería Don Beto", "P-0121"));
        Assert.False(BuscadorTexto.Coincide("fonda", "Taquería Don Beto", "P-0121"));
    }

    [Fact]
    public void RN16_ConsultaVacia_MuestraTodo()
    {
        Assert.True(BuscadorTexto.Coincide("", "Taquería Don Beto"));
    }
}
