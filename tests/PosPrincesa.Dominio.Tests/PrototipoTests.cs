using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

/// <summary>Lo que muestran las pantallas del prototipo debe coincidir con lo que calcula el sistema.</summary>
public class PrototipoTests
{
    [Fact]
    public void Prototipo_VentaT0123_Taqueria_TotalYCambio()
    {
        var venta = Venta(
            ("Bistec", Kg(1.250m), 175m),
            ("Molida", Kg(0.500m), 120m),
            ("Chamorro", Kg(2.000m), 160m),
            ("Espinazo", Kg(1.500m), 95m),
            ("Pata", Kg(0.800m), 70m),
            ("Salchicha pavo 500 g", Pza(2), 43m));

        Assert.Equal(
            [P(218.75m), P(60m), P(320m), P(142.50m), P(56m), P(86m)],
            venta.Renglones.Select(r => r.Importe));
        Assert.Equal(P(883.25m), venta.Total);

        var cobro = venta.Cobrar(Ticket(123), FormaPago.Efectivo, P(1000m), null, Ahora);

        Assert.True(cobro.EsExito);
        Assert.Equal("T-0123", venta.Folio.ToString());
        Assert.Equal(P(116.75m), venta.Pago!.Cambio);
    }

    [Fact]
    public void Prototipo_PedidoP0121_DonBeto_Total()
    {
        var pedido = Pedido.Crear(FolioPedido(121), clienteId: 1, Ahora.AddDays(1), "Para las 7 am", 1, Ahora);
        pedido.AgregarRenglon(1, "Bistec", Kg(5m), P(175m));
        pedido.AgregarRenglon(2, "Molida", Kg(3m), P(120m));
        pedido.AgregarRenglon(3, "Chamorro", Kg(4m), P(160m));

        Assert.Equal("P-0121", pedido.Folio.ToString());
        Assert.Equal(P(1875m), pedido.Total);
    }
}
