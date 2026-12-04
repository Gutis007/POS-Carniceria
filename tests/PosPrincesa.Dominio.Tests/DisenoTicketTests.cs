using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

/// <summary>D-115: acomodo del ticket que elige el Dueño en Ajustes.</summary>
public class DisenoTicketTests
{
    [Fact]
    public void D115_Predeterminado_EsElTicketDeAntes()
    {
        var d = DisenoTicket.Predeterminado;
        Assert.Equal(
            [SeccionTicket.Encabezado, SeccionTicket.DatosVenta, SeccionTicket.Productos, SeccionTicket.Totales, SeccionTicket.Pie],
            d.Orden);
        Assert.True(d.MostrarFechaHora && d.MostrarCajero && d.MostrarCliente && d.MostrarPrecioUnitario && d.MostrarPago && d.MostrarCambio);
        Assert.True(d.NombreGrande && d.TotalGrande);
        Assert.Equal((AlineacionTicket.Centrado, AlineacionTicket.Centrado), (d.AlineacionEncabezado, d.AlineacionPie));
    }

    [Fact]
    public void D115_Mover_SubeYBajaUnLugar_YEnLaOrillaNoSeMueve()
    {
        var d = DisenoTicket.Predeterminado.Mover(SeccionTicket.Pie, -1);
        Assert.Equal(SeccionTicket.Pie, d.Orden[3]);
        Assert.Equal(SeccionTicket.Totales, d.Orden[4]);

        Assert.Equal(DisenoTicket.Predeterminado, DisenoTicket.Predeterminado.Mover(SeccionTicket.Encabezado, -1));
        Assert.Equal(DisenoTicket.Predeterminado, DisenoTicket.Predeterminado.Mover(SeccionTicket.Pie, +1));
        Assert.Equal(DisenoTicket.Predeterminado, d.Mover(SeccionTicket.Pie, +1));
    }

    [Fact]
    public void D115_Orden_LlevaLasCincoSeccionesUnaSolaVez()
    {
        var repetida = DisenoTicket.ConOrden(DisenoTicket.Predeterminado,
            [SeccionTicket.Encabezado, SeccionTicket.Encabezado, SeccionTicket.Productos, SeccionTicket.Totales, SeccionTicket.Pie]);
        Assert.Equal("El ticket debe tener las cinco secciones, cada una una sola vez.", repetida.MensajeError);
        Assert.True(DisenoTicket.ConOrden(DisenoTicket.Predeterminado, [SeccionTicket.Productos]).EsFalla);

        var invertido = DisenoTicket.ConOrden(DisenoTicket.Predeterminado, DisenoTicket.OrdenOriginal.Reverse().ToList());
        Assert.Equal(SeccionTicket.Pie, invertido.Valor.Orden[0]);
    }

    [Fact]
    public void D115_Descripcion_DiceQueCambio_ParaLaBitacora()
    {
        var d = DisenoTicket.Predeterminado.Mover(SeccionTicket.DatosVenta, +1) with
        {
            MostrarCliente = false,
            MostrarCambio = false,
            NombreGrande = false,
            AlineacionPie = AlineacionTicket.Izquierda,
        };

        Assert.Equal(
            "orden Encabezado, Productos, Datos de la venta, Totales y pago, Pie; sin cliente, cambio; nombre normal; TOTAL grande; " +
            "encabezado centrado; pie a la izquierda",
            d.Descripcion());
        Assert.Contains("imprime todos los datos", DisenoTicket.Predeterminado.Descripcion());
        Assert.NotEqual(DisenoTicket.Predeterminado, d);
        Assert.Equal(d, d with { });
    }

    [Fact]
    public void P11_FolioProductosYTotal_NoSePuedenOcultar()
    {
        // PENDIENTE-CONFIRMAR (P-11): el acomodo no tiene casillas para el folio, los productos ni el TOTAL.
        var propiedades = typeof(DisenoTicket).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain("MostrarFolio", propiedades);
        Assert.DoesNotContain("MostrarProductos", propiedades);
        Assert.DoesNotContain("MostrarTotal", propiedades);
    }
}
