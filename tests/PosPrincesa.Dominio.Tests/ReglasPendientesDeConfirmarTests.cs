using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

/// <summary>
/// Reglas que agregó el prototipo y aún no confirma el usuario. Cada prueba lleva el ID P-xx
/// en el nombre para encontrarla y cambiarla fácilmente.
/// P-08 (copia antes de restaurar) y P-09 (falla de impresora) son flujos de Aplicación:
/// sus pruebas van en PosPrincesa.Aplicacion.Tests cuando se construyan (pasos 11 y 6).
/// </summary>
public class ReglasPendientesDeConfirmarTests
{
    [Fact]
    public void P01_EditarPedido_RenglonNuevoUsaPrecioVigente_YExistentesConservanElSuyo()
    {
        var pedido = Pedido.Crear(FolioPedido(121), 1, Ahora.AddDays(1), null, 1, Ahora);
        var bistec = pedido.AgregarRenglon(1, "Bistec", Kg(5m), P(175m)).Valor;

        // Días después sube el precio: el renglón existente no cambia; el nuevo usa el de hoy.
        pedido.CambiarCantidad(bistec, Kg(6m));
        var molida = pedido.AgregarRenglon(2, "Molida", Kg(3m), precioVigente: P(125m)).Valor;

        Assert.Equal(P(175m), bistec.PrecioFijado);
        Assert.Equal(P(125m), molida.PrecioFijado);
        Assert.Equal(P(6m * 175m + 3m * 125m), pedido.Total);
    }

    [Fact]
    public void P01_PedidoSurtidoOCancelado_NoSeEdita()
    {
        var pedido = Pedido.Crear(FolioPedido(1), 1, Ahora, null, 1, Ahora);
        pedido.Cancelar("El cliente ya no lo quiere");
        Assert.True(pedido.AgregarRenglon(1, "Bistec", Kg(1m), P(175m)).EsFalla);
        Assert.True(pedido.Cancelar("otra vez").EsFalla);
    }

    [Fact]
    public void P02_SurtirConCantidadAjustada_UsaElPrecioDelPedido()
    {
        var pedido = Pedido.Crear(FolioPedido(121), 1, Ahora, null, 1, Ahora);
        var bistec = pedido.AgregarRenglon(1, "Bistec", Kg(5m), P(175m)).Valor;

        var venta = Venta();
        venta.AgregarRenglonDePedido(bistec, cantidadSurtida: Kg(5.12m));

        Assert.Equal(P(175m), venta.Renglones[0].PrecioUnitario);
        Assert.Equal(P(896m), venta.Renglones[0].Importe);
        Assert.Equal(Kg(5m), bistec.Cantidad); // El pedido no cambia.
    }

    [Fact]
    public void P03_AjustePorPorcentaje_SoloCambiaPrecioNormal()
    {
        var precioNormal = P(185m);
        var nuevoNormal = AjustadorPrecios.AjustarPrecioNormal(precioNormal, 10m).Valor;
        Assert.Equal(P(203.50m), nuevoNormal);

        // El tipo en porcentaje se recalcula solo; la lista propia y el precio especial no cambian.
        Assert.Equal(P(193.33m), CalculadoraPrecio.PrecioPorUnidad(nuevoNormal, TipoPorcentaje(5m), null, null));
        Assert.Equal(P(175m), CalculadoraPrecio.PrecioPorUnidad(nuevoNormal, TipoLista(), P(175m), null));
        Assert.Equal(P(170m), CalculadoraPrecio.PrecioPorUnidad(nuevoNormal, TipoLista(), P(175m), P(170m)));
    }

    [Fact]
    public void P03_AjusteQueDejariaPrecioEnCero_Falla()
    {
        Assert.True(AjustadorPrecios.AjustarPrecioNormal(P(185m), -100m).EsFalla);
    }

    [Fact]
    public void P04_CambioEnTipoDeCliente_SoloAplicaAVentasNuevas()
    {
        var fondita = TipoPorcentaje(5m);
        var venta = Venta();
        venta.AgregarRenglon(1, "Bistec", Kg(1m), CalculadoraPrecio.PrecioPorUnidad(P(185m), fondita, null, null));

        fondita.Configurar("Fondita", ModoPrecio.Porcentaje, Porcentaje.De(10m));

        Assert.Equal(P(175.75m), venta.Renglones[0].PrecioUnitario);
        Assert.Equal(P(166.50m), CalculadoraPrecio.PrecioPorUnidad(P(185m), fondita, null, null));
    }

    [Fact]
    public void P05_GastoRecurrente_SeConfirmaAlPagarConElMontoReal()
    {
        var luz = GastoRecurrente.Crear("Luz", 4, P(1200m), aproximado: true, FrecuenciaGasto.Mensual, dia: 10, avisarDiasAntes: 3).Valor;

        var gasto = luz.ConfirmarPago(P(1347.50m), FormaPago.Transferencia, 1, null, Ahora).Valor;

        Assert.Equal(P(1347.50m), gasto.Monto);
        Assert.Equal(4, gasto.CategoriaGastoId);
    }

    [Fact]
    public void P06_RestablecerPin_PideAutorizacionDelDueno()
    {
        var ana = Usuario.Crear("Ana", Rol.Cajero, "hash-ana").Valor;
        var luis = Usuario.Crear("Luis", Rol.Cajero, "hash-luis").Valor;
        var donChuy = Usuario.Crear("Don Chuy", Rol.Dueno, "hash-chuy").Valor;

        Assert.True(ana.RestablecerPin("hash-nuevo", autorizo: luis).EsFalla);
        Assert.Equal("hash-ana", ana.HashPin);

        Assert.True(ana.RestablecerPin("hash-nuevo", autorizo: donChuy).EsExito);
        Assert.Equal("hash-nuevo", ana.HashPin);
    }

    [Fact]
    public void P07_UsuarioConTurnoAbierto_NoSeDesactiva()
    {
        var ana = Usuario.Crear("Ana", Rol.Cajero, "hash").Valor;
        Assert.True(ana.Desactivar(tieneTurnoAbierto: true).EsFalla);
        Assert.True(ana.Activo);
        Assert.True(ana.Desactivar(tieneTurnoAbierto: false).EsExito);
        Assert.False(ana.Activo);
    }
}
