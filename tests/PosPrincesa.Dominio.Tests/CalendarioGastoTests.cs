using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

/// <summary>D-70: fechas de pago de los gastos recurrentes; RF-46: el recordatorio.</summary>
public sealed class CalendarioGastoTests
{
    private static readonly DateOnly Hoy = new(2026, 11, 4); // Miércoles.

    [Fact]
    public void D70_Mensual_ComoElPrototipo_GasDelLocalDia20()
    {
        var pago = CalendarioGasto.SiguientePago(FrecuenciaGasto.Mensual, 20, Hoy);
        Assert.Equal(new DateOnly(2026, 11, 20), pago); // Viernes 20 nov.
        Assert.Equal(new DateOnly(2026, 11, 17), pago.AddDays(-3)); // Primer aviso: martes 17 nov.
        Assert.Equal(new DateOnly(2026, 12, 20), CalendarioGasto.PagoPosterior(FrecuenciaGasto.Mensual, 20, pago));
    }

    [Fact]
    public void D70_Mensual_SiYaPasoElDia_EsElMesSiguiente_YEnMesesCortosElUltimoDia()
    {
        Assert.Equal(new DateOnly(2026, 12, 3), CalendarioGasto.SiguientePago(FrecuenciaGasto.Mensual, 3, Hoy));
        Assert.Equal(new DateOnly(2027, 2, 28), CalendarioGasto.SiguientePago(FrecuenciaGasto.Mensual, 31, new DateOnly(2027, 2, 1)));
        Assert.Equal(new DateOnly(2027, 3, 31), CalendarioGasto.PagoPosterior(FrecuenciaGasto.Mensual, 31, new DateOnly(2027, 2, 28)));
    }

    [Fact]
    public void D70_Semanal_EsElDiaDeLaSemana()
    {
        var sabado = CalendarioGasto.SiguientePago(FrecuenciaGasto.Semanal, (int)DayOfWeek.Saturday, Hoy);
        Assert.Equal(new DateOnly(2026, 11, 7), sabado); // "Sueldo de Luis · Sábado 7 nov".
        Assert.Equal(Hoy, CalendarioGasto.SiguientePago(FrecuenciaGasto.Semanal, (int)DayOfWeek.Wednesday, Hoy));
        Assert.Equal(new DateOnly(2026, 11, 14), CalendarioGasto.PagoPosterior(FrecuenciaGasto.Semanal, (int)DayOfWeek.Saturday, sabado));
    }

    [Fact]
    public void D70_Quincenal_Dias15YUltimo()
    {
        Assert.Equal(new DateOnly(2026, 11, 15), CalendarioGasto.SiguientePago(FrecuenciaGasto.Quincenal, 0, Hoy));
        Assert.Equal(new DateOnly(2026, 11, 30), CalendarioGasto.PagoPosterior(FrecuenciaGasto.Quincenal, 0, new DateOnly(2026, 11, 15)));
        Assert.Equal(new DateOnly(2026, 12, 15), CalendarioGasto.PagoPosterior(FrecuenciaGasto.Quincenal, 0, new DateOnly(2026, 11, 30)));
        Assert.Equal(new DateOnly(2027, 2, 28), CalendarioGasto.PagoPosterior(FrecuenciaGasto.Quincenal, 0, new DateOnly(2027, 2, 15)));
    }

    [Theory]
    [InlineData(FrecuenciaGasto.Semanal, 7)]
    [InlineData(FrecuenciaGasto.Mensual, 0)]
    [InlineData(FrecuenciaGasto.Mensual, 32)]
    public void D70_DiaFueraDeRango_NoSeAcepta(FrecuenciaGasto frecuencia, int dia) =>
        Assert.True(GastoRecurrente.Crear("Renta", 1, Dinero.Pesos(3500m), false, frecuencia, dia, 3, hoyLocal: Hoy).EsFalla);

    [Fact]
    public void RF46_Recordatorio_CuandoFaltanLosDiasDeAvisoOMenos()
    {
        var pago = new DateOnly(2026, 11, 7);
        Assert.True(CalendarioGasto.EnAviso(pago, 3, Hoy));   // Faltan 3.
        Assert.False(CalendarioGasto.EnAviso(pago, 2, Hoy));  // Faltan 3, avisa con 2.
        Assert.True(CalendarioGasto.EnAviso(new DateOnly(2026, 11, 1), 0, Hoy)); // Ya pasó.
        Assert.Equal(-3, CalendarioGasto.DiasParaPago(new DateOnly(2026, 11, 1), Hoy));
    }

    [Fact]
    public void P05_AlPagarlo_AvanzaElSiguientePago_YElGastoLlevaProveedor()
    {
        var gas = GastoRecurrente.Crear("Gas del local", 4, Dinero.Pesos(450m), true, FrecuenciaGasto.Mensual, 20, 3,
            FormaPago.Efectivo, "Gas del Pacífico", Hoy).Valor;
        Assert.Equal(new DateOnly(2026, 11, 20), gas.ProximoPago);

        var gasto = gas.ConfirmarPago(Dinero.Pesos(472.30m), FormaPago.Efectivo, 1, 7, new DateTime(2026, 11, 20, 16, 0, 0, DateTimeKind.Utc)).Valor;

        Assert.Equal(Dinero.Pesos(472.30m), gasto.Monto);
        Assert.Equal("Gas del Pacífico", gasto.Proveedor);
        Assert.Equal(new DateOnly(2026, 12, 20), gas.ProximoPago);
    }
}
