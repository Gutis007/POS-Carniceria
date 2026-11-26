using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

public sealed class ReportesTests
{
    private static DateOnly F(int mes, int dia) => new(2026, mes, dia);

    [Fact]
    public void RF55_Semana_VaDeLunesADomingo_ComoElPrototipo()
    {
        // Prototipo 04: "26 oct 2026 al 1 nov 2026" (el 30 oct es viernes).
        var semana = PeriodoReporte.Del(TipoPeriodo.Semana, F(10, 30));
        Assert.Equal((F(10, 26), F(11, 1), 7), (semana.Desde, semana.Hasta, semana.Dias));
        Assert.Equal(semana, PeriodoReporte.Del(TipoPeriodo.Semana, F(11, 1))); // El domingo cierra la semana.
    }

    [Fact]
    public void RF55_DiaMesYRango()
    {
        Assert.Equal((F(11, 4), F(11, 4)), (PeriodoReporte.Del(TipoPeriodo.Dia, F(11, 4)).Desde, PeriodoReporte.Del(TipoPeriodo.Dia, F(11, 4)).Hasta));
        var febrero = PeriodoReporte.Del(TipoPeriodo.Mes, new DateOnly(2028, 2, 10));
        Assert.Equal((new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29)), (febrero.Desde, febrero.Hasta));
        var rango = PeriodoReporte.Rango(F(11, 10), F(11, 3)); // Al revés también se entiende.
        Assert.Equal((F(11, 3), F(11, 10), 8), (rango.Desde, rango.Hasta, rango.Dias));
    }

    [Fact]
    public void RF59_PeriodoAnterior()
    {
        Assert.Equal(F(10, 19), PeriodoReporte.Del(TipoPeriodo.Semana, F(10, 30)).Anterior().Desde);
        Assert.Equal((F(9, 1), F(9, 30)), (PeriodoReporte.Del(TipoPeriodo.Mes, F(10, 30)).Anterior().Desde, PeriodoReporte.Del(TipoPeriodo.Mes, F(10, 30)).Anterior().Hasta));
        var rango = PeriodoReporte.Rango(F(11, 3), F(11, 10)).Anterior();
        Assert.Equal((F(10, 26), F(11, 2)), (rango.Desde, rango.Hasta));
        Assert.Equal(F(11, 2), PeriodoReporte.Del(TipoPeriodo.Semana, F(10, 30)).Mover(1).Desde);
    }

    [Theory]
    [InlineData(11, 7, 11, 4, AntiguedadSaldo.AlCorriente)]    // Faltan 3 días con umbral 3 (D-12, D-64).
    [InlineData(11, 6, 11, 4, AntiguedadSaldo.PorVencer)]      // Faltan 2.
    [InlineData(11, 4, 11, 4, AntiguedadSaldo.PorVencer)]      // Vence hoy.
    [InlineData(11, 3, 11, 4, AntiguedadSaldo.Vencido1a7)]     // 1 día de atraso.
    [InlineData(10, 28, 11, 4, AntiguedadSaldo.Vencido1a7)]    // 7 días.
    [InlineData(10, 27, 11, 4, AntiguedadSaldo.VencidoMasDe7)] // 8 días.
    public void Pantalla04c_AntiguedadDeLosSaldos(int mesVence, int diaVence, int mesHoy, int diaHoy, AntiguedadSaldo esperada) =>
        Assert.Equal(esperada, ClasificadorAntiguedad.Clasificar(F(mesVence, diaVence), F(mesHoy, diaHoy), 3));

    [Fact]
    public void RF57_RF59_PromedioMejorYPeorDia_ConLosDatosDelPrototipo()
    {
        // Prototipo 04: Lun $1,450 … Dom $1,090; el mejor día es el sábado ($2,640).
        decimal[] ingresos = [1450m, 1620m, 1580m, 1790m, 2310m, 2640m, 1090m];
        var dias = ingresos.Select((m, i) => new MovimientoDia(F(10, 26).AddDays(i), Dinero.Pesos(m), Dinero.Cero)).ToList();
        var estadistica = EstadisticaDias.De(dias);

        Assert.Equal(Dinero.Pesos(1782.86m), estadistica.PromedioIngresos); // 12,480 / 7.
        Assert.Equal(F(10, 31), estadistica.MejorDia!.Value.Dia);
        Assert.Equal(F(11, 1), estadistica.PeorDia!.Value.Dia);
    }

    [Fact]
    public void RF57_SinIngresos_NoHayMejorDia()
    {
        var dias = new[] { new MovimientoDia(F(11, 4), Dinero.Cero, Dinero.Pesos(100m)) };
        Assert.Null(EstadisticaDias.De(dias).MejorDia);
        Assert.Null(EstadisticaDias.De(dias).PeorDia);
    }

    [Fact]
    public void D92_GastoFueraDeLoHabitual_MasDelDobleDelPromedioDe4Semanas()
    {
        var hoy = F(11, 20);
        GastoDelDia[] anteriores =
        [
            new(F(10, 23), Dinero.Pesos(9000m)),  // 28 días antes: entra.
            new(F(10, 22), Dinero.Pesos(50000m)), // 29 días antes: ya no cuenta.
            new(F(11, 10), Dinero.Pesos(1000m)),
            new(F(11, 20), Dinero.Pesos(70000m)), // El mismo día no cuenta.
        ];
        var promedio = DetectorGastosInusuales.Promedio(hoy, anteriores);
        Assert.Equal(Dinero.Pesos(5000m), promedio);

        Assert.False(DetectorGastosInusuales.EsFueraDeLoHabitual(Dinero.Pesos(10000m), promedio)); // Justo el doble: no.
        Assert.True(DetectorGastosInusuales.EsFueraDeLoHabitual(Dinero.Pesos(10000.01m), promedio));
        Assert.Null(DetectorGastosInusuales.Promedio(hoy, []));
        Assert.False(DetectorGastosInusuales.EsFueraDeLoHabitual(Dinero.Pesos(99999m), null)); // Sin historia no avisa.
    }

    [Fact]
    public void Pantalla04d_PorcentajeDeDescuento_YCambioContraElPeriodoAnterior()
    {
        Assert.Equal(12.0m, CalculadoraReportes.PorcentajeDescuento(Dinero.Pesos(100.50m), Dinero.Pesos(837.50m)));
        Assert.Equal(0m, CalculadoraReportes.PorcentajeDescuento(Dinero.Pesos(10m), Dinero.Cero));
        Assert.Equal(25, CalculadoraReportes.CambioPorcentual(Dinero.Pesos(12500m), Dinero.Pesos(10000m)));
        Assert.Null(CalculadoraReportes.CambioPorcentual(Dinero.Pesos(100m), Dinero.Cero));
    }
}
