using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Tests;

/// <summary>Fábricas de datos de prueba, basadas en los datos del prototipo (docs/pantallas.md).</summary>
internal static class Datos
{
    public static readonly DateTime Ahora = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);

    public static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    public static Cantidad Kg(decimal kilos) => Cantidad.Crear(kilos, UnidadVenta.Kilo, 100m).Valor;

    public static Cantidad Pza(decimal piezas) => Cantidad.Crear(piezas, UnidadVenta.Pieza, 100m).Valor;

    public static Folio Ticket(int numero) => new(SerieFolio.Ticket, numero);

    public static Folio FolioPedido(int numero) => new(SerieFolio.Pedido, numero);

    public static Cliente Cliente(string nombre = "Taquería Don Beto", decimal limite = 5000m, int plazoDias = 7)
    {
        var cliente = Entidades.Cliente.Crear(nombre, tipoClienteId: 2).Valor;
        cliente.CambiarCredito(P(limite), plazoDias);
        return cliente;
    }

    public static Venta Venta(params (string Producto, Cantidad Cantidad, decimal Precio)[] renglones)
    {
        var venta = Entidades.Venta.Iniciar(turnoId: 1, usuarioId: 1, clienteId: null, tipoClienteId: null, Ahora);
        for (var i = 0; i < renglones.Length; i++)
        {
            venta.AgregarRenglon(i + 1, renglones[i].Producto, renglones[i].Cantidad, P(renglones[i].Precio));
        }

        return venta;
    }

    public static Venta VentaCobrada(FormaPago forma, decimal total, int folio = 1)
    {
        var venta = Venta(("Producto", Pza(1), total));
        venta.Cobrar(Ticket(folio), forma, forma == FormaPago.Efectivo ? P(total) : null, null, Ahora);
        return venta;
    }

    /// <summary>Venta a crédito cobrada en <paramref name="fechaUtc"/> con su cuenta por cobrar.</summary>
    public static CuentaPorCobrar CuentaACredito(Cliente cliente, decimal total, int folio, DateTime fechaUtc) =>
        CuentaPorCobrar.Crear(VentaACredito(cliente, total, folio, fechaUtc), cliente, DateOnly.FromDateTime(fechaUtc));

    public static Venta VentaACredito(Cliente cliente, decimal total, int folio, DateTime fechaUtc)
    {
        var venta = Entidades.Venta.Iniciar(1, 1, cliente.Id, cliente.TipoClienteId, fechaUtc);
        venta.AgregarRenglon(1, "Bistec", Pza(1), P(total));
        var cobro = venta.Cobrar(Ticket(folio), FormaPago.Credito, null, cliente, fechaUtc);
        Assert.True(cobro.EsExito, cobro.MensajeError);
        return venta;
    }

    public static TipoCliente TipoPorcentaje(decimal porcentaje, string nombre = "Fondita") =>
        TipoCliente.Crear(nombre, ModoPrecio.Porcentaje, Porcentaje.De(porcentaje)).Valor;

    public static TipoCliente TipoLista(string nombre = "Taquería") =>
        TipoCliente.Crear(nombre, ModoPrecio.ListaPropia).Valor;
}
