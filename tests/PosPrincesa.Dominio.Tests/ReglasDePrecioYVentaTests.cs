using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

public class ReglasDePrecioYVentaTests
{
    // ---------- RN-01 ----------

    [Fact]
    public void RN01_PrecioEspecial_GanaSobreListaDelTipo()
    {
        var precio = CalculadoraPrecio.PrecioPorUnidad(P(185m), TipoLista(), precioDeLista: P(175m), precioEspecial: P(170m));
        Assert.Equal(P(170m), precio);
    }

    [Fact]
    public void RN01_PrecioEspecial_GanaSobrePorcentajeDelTipo()
    {
        var precio = CalculadoraPrecio.PrecioPorUnidad(P(185m), TipoPorcentaje(5m), null, precioEspecial: P(160m));
        Assert.Equal(P(160m), precio);
    }

    [Fact]
    public void RN01_ListaPropia_GanaSobrePrecioNormal()
    {
        var precio = CalculadoraPrecio.PrecioPorUnidad(P(185m), TipoLista(), precioDeLista: P(175m), null);
        Assert.Equal(P(175m), precio);
    }

    [Fact]
    public void RN01_ListaPropiaSinPrecioDelProducto_UsaPrecioNormal()
    {
        var precio = CalculadoraPrecio.PrecioPorUnidad(P(185m), TipoLista(), precioDeLista: null, null);
        Assert.Equal(P(185m), precio);
    }

    [Fact]
    public void RN01_TipoEnPorcentaje_DescuentaSobrePrecioNormal_FonditaBistec()
    {
        // Prototipo: Fondita usa 5 % menos; Bistec $185.00 queda en $175.75.
        var precio = CalculadoraPrecio.PrecioPorUnidad(P(185m), TipoPorcentaje(5m), null, null);
        Assert.Equal(P(175.75m), precio);
    }

    [Fact]
    public void RN01_SinClienteNiTipo_UsaPrecioNormal()
    {
        Assert.Equal(P(185m), CalculadoraPrecio.PrecioPorUnidad(P(185m), null, null, null));
    }

    // ---------- RN-02 y RN-03 ----------

    [Fact]
    public void RN02_Importe_0333KgPor175_RedondeaAlCentavo()
    {
        // 0.333 × 175.00 = 58.275 → 58.28 (redondeo comercial).
        Assert.Equal(P(58.28m), CalculadoraVenta.Importe(Kg(0.333m), P(175m)));
    }

    [Fact]
    public void RN02_Importe_MedioCentavo_SubeAlSiguienteCentavo()
    {
        Assert.Equal(P(0.01m), CalculadoraVenta.Importe(Kg(0.001m), P(5m)));
    }

    [Fact]
    public void RN02_Importe_EnPiezas()
    {
        Assert.Equal(P(86m), CalculadoraVenta.Importe(Pza(2), P(43m)));
    }

    [Fact]
    public void RN03_Total_EsSumaDeImportesMenosDescuento()
    {
        var total = CalculadoraVenta.Total([P(218.75m), P(60m)], descuento: P(28.75m));
        Assert.Equal(P(250m), total);
    }

    // ---------- RN-04 ----------

    private static readonly Porcentaje Limite = Porcentaje.De(10m);

    [Fact]
    public void RN04_DescuentoJustoEnElLimite_NoRequiereAutorizacion()
    {
        var evaluacion = PoliticaDescuento.Evaluar(P(883.25m), new(TipoDescuento.Porcentaje, 10m, "Cliente frecuente"), Limite);
        Assert.True(evaluacion.EsExito);
        Assert.False(evaluacion.Valor.RequiereAutorizacion);
        Assert.Equal(P(88.33m), evaluacion.Valor.Monto); // 88.325 → 88.33
    }

    [Fact]
    public void RN04_DescuentoArribaDelLimite_RequiereAutorizacion()
    {
        var evaluacion = PoliticaDescuento.Evaluar(P(1000m), new(TipoDescuento.Porcentaje, 10.01m, "Cliente frecuente"), Limite);
        Assert.True(evaluacion.Valor.RequiereAutorizacion);
    }

    [Theory]
    [InlineData(100.00, false)]
    [InlineData(100.01, true)]
    public void RN04_DescuentoPorMonto_SeComparaContraElLimite(decimal monto, bool requiere)
    {
        var evaluacion = PoliticaDescuento.Evaluar(P(1000m), new(TipoDescuento.Monto, monto, "Redondeo"), Limite);
        Assert.Equal(requiere, evaluacion.Valor.RequiereAutorizacion);
    }

    [Fact]
    public void RN04_DescuentoSinMotivo_Falla()
    {
        Assert.True(PoliticaDescuento.Evaluar(P(1000m), new(TipoDescuento.Monto, 10m, " "), Limite).EsFalla);
    }

    [Fact]
    public void RN04_DescuentoMayorQueLaVenta_Falla()
    {
        Assert.True(PoliticaDescuento.Evaluar(P(100m), new(TipoDescuento.Monto, 100.01m, "Error"), Limite).EsFalla);
    }

    [Fact]
    public void RN04_VentaNoAplicaDescuentoSobreLimiteSinAutorizacion()
    {
        var venta = Venta(("Bistec", Kg(1m), 1000m));
        var evaluacion = PoliticaDescuento.Evaluar(venta.Subtotal, new(TipoDescuento.Porcentaje, 15m, "Amigo"), Limite).Valor;

        Assert.True(venta.AplicarDescuento(evaluacion, autorizoId: null).EsFalla);
        Assert.True(venta.AplicarDescuento(evaluacion, autorizoId: 1).EsExito);
        Assert.Equal(P(850m), venta.Total);
        Assert.Equal(1, venta.DescuentoAutorizadoPor);
    }

    // ---------- RN-05 ----------

    [Fact]
    public void RN05_VentaACreditoSinCliente_Falla()
    {
        var venta = Venta(("Bistec", Kg(1m), 185m));
        var cobro = venta.Cobrar(Ticket(1), FormaPago.Credito, null, cliente: null, Ahora);
        Assert.True(cobro.EsFalla);
        Assert.Equal(EstadoVenta.EnCaptura, venta.Estado);
    }

    [Fact]
    public void RN05_VentaACreditoConClienteDeBaja_Falla()
    {
        var cliente = Cliente();
        cliente.DarDeBaja(Dinero.Cero, 0, 1, null, new DateTime(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc));
        Assert.True(PoliticaCredito.ValidarCliente(cliente).EsFalla);
    }

    [Fact]
    public void RN05_VentaACreditoQuePasaElLimite_RequiereAutorizacion()
    {
        var cliente = Cliente(limite: 5000m);
        Assert.False(PoliticaCredito.Evaluar(cliente, P(2270m), P(2730m)).Valor.RequiereAutorizacion);
        Assert.True(PoliticaCredito.Evaluar(cliente, P(2270m), P(2730.01m)).Valor.RequiereAutorizacion);
    }

    // ---------- RN-06 ----------

    [Fact]
    public void RN06_VentaCobrada_SoloPasaACanceladaConMotivoYAutorizacion()
    {
        var venta = VentaCobrada(FormaPago.Efectivo, 500m);

        Assert.True(venta.Cancelar("  ", autorizoId: 1, Ahora).EsFalla);
        Assert.True(venta.Cancelar("Se equivocó de producto", autorizoId: 1, Ahora).EsExito);

        Assert.Equal(EstadoVenta.Cancelada, venta.Estado);
        Assert.Equal(1, venta.CanceladaAutorizadaPor);
        Assert.Equal(P(500m), venta.Total); // Se conserva la venta completa.
        Assert.Single(venta.Renglones);
    }

    [Fact]
    public void RN06_VentaSinCobrarOCancelada_NoSeCancela()
    {
        Assert.True(Venta(("Bistec", Kg(1m), 185m)).Cancelar("x", 1, Ahora).EsFalla);

        var venta = VentaCobrada(FormaPago.Efectivo, 100m);
        venta.Cancelar("x", 1, Ahora);
        Assert.True(venta.Cancelar("otra vez", 1, Ahora).EsFalla);
    }

    [Fact]
    public void RN06_VentaNoTieneMetodoParaBorrar()
    {
        var metodos = typeof(Venta).GetMethods().Select(m => m.Name);
        Assert.DoesNotContain(metodos, n => n.Contains("Borrar", StringComparison.OrdinalIgnoreCase) || n.Contains("Eliminar", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RN06_VentaCobrada_NoAceptaCambios()
    {
        var venta = VentaCobrada(FormaPago.Tarjeta, 100m);
        Assert.True(venta.AgregarRenglon(2, "Molida", Kg(1m), P(120m)).EsFalla);
        Assert.True(venta.QuitarRenglon(venta.Renglones[0]).EsFalla);
    }

    // ---------- RN-07 ----------

    [Fact]
    public void RN07_FoliosSonConsecutivosYNoSeReutilizan()
    {
        var contador = new ContadorFolio(SerieFolio.Ticket, ultimo: 122);
        Assert.Equal("T-0123", contador.Siguiente().ToString());
        Assert.Equal("T-0124", contador.Siguiente().ToString());
        Assert.Equal(124, contador.Ultimo);
    }

    [Fact]
    public void RN07_SeriesDeTicketYPedidoSonIndependientes()
    {
        var tickets = new ContadorFolio(SerieFolio.Ticket);
        var pedidos = new ContadorFolio(SerieFolio.Pedido);
        tickets.Siguiente();
        Assert.Equal("P-0001", pedidos.Siguiente().ToString());
    }

    // ---------- RN-12 ----------

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RN12_CantidadCeroONegativa_Falla(decimal valor)
    {
        Assert.True(ValidadorCantidad.Validar(valor, UnidadVenta.Kilo, 100m).EsFalla);
        Assert.True(ValidadorCantidad.Validar(valor, UnidadVenta.Pieza, 100m).EsFalla);
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(1.25)]
    [InlineData(100.000)]
    public void RN12_KilosValidos_SeAceptan(decimal valor)
    {
        Assert.True(ValidadorCantidad.Validar(valor, UnidadVenta.Kilo, 100m).EsExito);
    }

    [Fact]
    public void RN12_KilosArribaDelMaximo_Falla()
    {
        Assert.True(ValidadorCantidad.Validar(100.001m, UnidadVenta.Kilo, 100m).EsFalla);
    }

    [Fact]
    public void RN12_KilosConMasDeTresDecimales_Falla()
    {
        Assert.True(ValidadorCantidad.Validar(1.2505m, UnidadVenta.Kilo, 100m).EsFalla);
    }

    [Fact]
    public void RN12_KilosArribaDelMaximo_MensajeSugiereElValorProbable()
    {
        var resultado = ValidadorCantidad.Validar(125m, UnidadVenta.Kilo, 100m);
        Assert.Equal("125 kg pasa el máximo de 100 kg por renglón. ¿Quisiste escribir 1.250 kg?", resultado.MensajeError);
    }

    [Fact]
    public void RN12_PiezasConDecimales_Falla()
    {
        Assert.True(ValidadorCantidad.Validar(2.5m, UnidadVenta.Pieza, 100m).EsFalla);
        Assert.True(ValidadorCantidad.Validar(2m, UnidadVenta.Pieza, 100m).EsExito);
    }

    [Fact]
    public void RN12_ElMaximoDeKilosNoAplicaAPiezas()
    {
        Assert.True(ValidadorCantidad.Validar(150m, UnidadVenta.Pieza, 100m).EsExito);
    }

    // ---------- RN-13 ----------

    [Fact]
    public void RN13_ProductoNoLlevaExistencias()
    {
        var propiedades = typeof(Producto).GetProperties().Select(p => p.Name);
        Assert.DoesNotContain(propiedades, n =>
            n.Contains("Existencia", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Inventario", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Stock", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- RN-19 ----------

    [Fact]
    public void RN19_PrecioDelPedidoSeConservaAunqueCambieElCatalogo()
    {
        var bistec = Producto.Crear("Bistec", 1, UnidadVenta.Kilo, P(175m)).Valor;
        var pedido = Pedido.Crear(FolioPedido(121), 1, Ahora.AddDays(1), null, 1, Ahora);
        var renglon = pedido.AgregarRenglon(1, bistec.Nombre, Kg(5m), bistec.PrecioNormal).Valor;

        bistec.CambiarPrecio(P(190m), usuarioId: 1, Ahora);

        var venta = Venta();
        venta.AgregarRenglonDePedido(renglon, renglon.Cantidad);
        Assert.Equal(P(175m), venta.Renglones[0].PrecioUnitario);
    }

    // ---------- Cobro ----------

    [Fact]
    public void Cobro_EnEfectivoMenorQueElTotal_Falla()
    {
        var venta = Venta(("Bistec", Kg(1m), 185m));
        Assert.True(venta.Cobrar(Ticket(1), FormaPago.Efectivo, P(184.99m), null, Ahora).EsFalla);
    }

    [Fact]
    public void Cobro_SinRenglones_Falla()
    {
        Assert.True(Venta().Cobrar(Ticket(1), FormaPago.Tarjeta, null, null, Ahora).EsFalla);
    }

    [Fact]
    public void Cobro_RegistraFolioYFecha()
    {
        var venta = VentaCobrada(FormaPago.Transferencia, 300m, folio: 7);
        Assert.Equal("T-0007", venta.Folio.ToString());
        Assert.Equal(Ahora, venta.CobradaUtc);
        Assert.Equal(P(300m), venta.Pago!.Monto);
    }
}
