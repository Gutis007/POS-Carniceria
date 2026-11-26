using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>
/// Pedidos (paso 8) con el ejemplo del prototipo: P-0121 de Taquería Don Beto, Bistec 5 kg, Molida 3 kg
/// y Chamorro 4 kg a precios de su lista = $1,875.00. Hoy es 4 nov, 08:00.
/// </summary>
public sealed class PedidosTests : IDisposable
{
    private readonly Entorno _entorno = new();
    private readonly Dictionary<string, int> _productos = [];

    public PedidosTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        contexto.Usuarios.Add(ana);
        var res = Categoria.Crear("Res", 1).Valor;
        contexto.Categorias.Add(res);
        contexto.SaveChanges();
        DuenoId = dueno.Id;

        var taqueria = contexto.TiposCliente.Single(t => t.Nombre == "Taquería");
        foreach (var (nombre, normal, lista) in new[] { ("Bistec", 185m, 175m), ("Molida", 130m, 120m), ("Chamorro", 170m, 160m), ("Cecina", 220m, 210m) })
        {
            var producto = Producto.Crear(nombre, res.Id, UnidadVenta.Kilo, P(normal)).Valor;
            contexto.Productos.Add(producto);
            contexto.SaveChanges();
            contexto.PreciosLista.Add(new PrecioLista(taqueria.Id, producto.Id, P(lista)));
            _productos[nombre] = producto.Id;
        }

        var beto = Cliente.Crear("Taquería Don Beto", taqueria.Id).Valor;
        beto.CambiarCredito(P(5000m), 7);
        contexto.Clientes.Add(beto);
        contexto.TurnosCaja.Add(TurnoCaja.Abrir(ana.Id, P(500m), _entorno.Reloj.AhoraUtc).Valor);
        contexto.SaveChanges();
        BetoId = beto.Id;
        TaqueriaId = taqueria.Id;

        _entorno.Sesion.Iniciar(ana.Id, Rol.Cajero, "Ana");
    }

    private int DuenoId { get; }

    private int BetoId { get; }

    private int TaqueriaId { get; }

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private static DateTime Local(int dia, int hora) => new(2026, 11, dia, hora, 0, 0);

    private PedidoBorrador BorradorP0121(DateTime entregaLocal) => new(
        null, BetoId, entregaLocal, "Bistec en tiras delgadas",
        [new(null, _productos["Bistec"], 5m), new(null, _productos["Molida"], 3m), new(null, _productos["Chamorro"], 4m)]);

    private async Task<int> CrearP0121Async(DateTime? entregaLocal = null)
    {
        using var op = _entorno.NuevaOperacion();
        var guardado = await op.Pedidos.GuardarAsync(BorradorP0121(entregaLocal ?? Local(4, 16)));
        Assert.True(guardado.EsExito, guardado.MensajeError);
        return (await op.Contexto.Pedidos.SingleAsync(p => p.Folio == guardado.Valor)).Id;
    }

    private void CambiarPrecioDeLista(string producto, decimal precio)
    {
        using var contexto = _entorno.NuevoContexto();
        var lista = contexto.PreciosLista.Single(l => l.ProductoId == _productos[producto] && l.TipoClienteId == TaqueriaId);
        contexto.PreciosLista.Remove(lista);
        contexto.SaveChanges();
        contexto.PreciosLista.Add(new PrecioLista(TaqueriaId, _productos[producto], P(precio)));
        contexto.SaveChanges();
    }

    [Fact]
    public async Task Prototipo_P0121_SeGuardaConFolioYPreciosDeSuLista()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var nuevo = await op.Pedidos.NuevoAsync(BetoId);
            Assert.Equal("P-0001", nuevo.Folio.ToString());
            Assert.Equal("Lista de precios: Taquería", nuevo.Lista);
            Assert.Equal(Local(5, 8), nuevo.EntregaLocal); // Mañana 08:00.
        }

        await CrearP0121Async();
        using var leer = _entorno.NuevaOperacion();
        var pendiente = Assert.Single(await leer.Pedidos.PendientesAsync());
        Assert.Equal("P-0001", pendiente.Folio.ToString());
        Assert.Equal(P(1875m), pendiente.Total);
        Assert.Equal("Bistec 5 kg, Molida 3 kg, Chamorro 4 kg", pendiente.Detalle);
        Assert.Equal(ClasificacionPedido.Hoy, pendiente.Clasificacion);
        Assert.Contains(await leer.Contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.PedidoCreado && b.Detalle.StartsWith("P-0001, Taquería Don Beto, $1,875.00"));
    }

    [Fact]
    public async Task RN08_PendientesClasificados_PorEntrega()
    {
        await CrearP0121Async(Local(4, 7));   // Ya pasó: Atrasado.
        await CrearP0121Async(Local(4, 17));  // Hoy.
        await CrearP0121Async(Local(5, 7));   // Mañana: Próximo.

        using var op = _entorno.NuevaOperacion();
        Assert.Equal(
            [ClasificacionPedido.Atrasado, ClasificacionPedido.Hoy, ClasificacionPedido.Proximo],
            (await op.Pedidos.PendientesAsync()).Select(p => p.Clasificacion));
    }

    [Fact]
    public async Task RN19_P01_AlEditar_LosRenglonesConservanSuPrecio_YLosNuevosUsanElDeHoy()
    {
        var id = await CrearP0121Async();
        CambiarPrecioDeLista("Bistec", 180m);
        CambiarPrecioDeLista("Cecina", 205m);

        using (var op = _entorno.NuevaOperacion())
        {
            var edicion = (await op.Pedidos.ParaEditarAsync(id)).Valor;
            var bistec = edicion.Renglones.Single(r => r.Producto == "Bistec");
            Assert.Equal(P(175m), bistec.Precio); // RN-19: no cambia con el catálogo.

            var renglones = edicion.Renglones
                .Where(r => r.Producto != "Molida") // Se quita.
                .Select(r => new RenglonBorrador(r.Id, r.ProductoId, r.Producto == "Bistec" ? 6m : r.Cantidad.Valor))
                .Append(new RenglonBorrador(null, _productos["Cecina"], 2m))
                .ToList();
            var guardado = await op.Pedidos.GuardarAsync(new PedidoBorrador(id, BetoId, Local(4, 18), null, renglones));
            Assert.True(guardado.EsExito, guardado.MensajeError);
        }

        using var leer = _entorno.NuevaOperacion();
        var pedido = (await leer.Pedidos.ParaEditarAsync(id)).Valor;
        Assert.Equal(
            [("Bistec", 6m, P(175m)), ("Chamorro", 4m, P(160m)), ("Cecina", 2m, P(205m))],
            pedido.Renglones.Select(r => (r.Producto, r.Cantidad.Valor, r.Precio)));
        Assert.Equal(Local(4, 18), pedido.EntregaLocal);
        Assert.Contains(await leer.Contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.PedidoEditado);
    }

    [Fact]
    public async Task RF31_Cancelar_PideMotivo_YElFolioNoSeReutiliza()
    {
        var id = await CrearP0121Async();
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Pedidos.CancelarAsync(id, " ")).EsFalla);
            Assert.True((await op.Pedidos.CancelarAsync(id, "El cliente ya no lo quiere: hoy no abre la taquería")).EsExito);
            Assert.Empty(await op.Pedidos.PendientesAsync());
            Assert.True((await op.Pedidos.ParaEditarAsync(id)).EsFalla);
        }

        await CrearP0121Async();
        using var leer = _entorno.NuevaOperacion();
        Assert.Equal("P-0002", Assert.Single(await leer.Pedidos.PendientesAsync()).Folio.ToString()); // RN-07
        Assert.Contains(await leer.Contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.PedidoCancelado && b.Detalle.Contains("Motivo: El cliente ya no lo quiere"));
    }

    [Fact]
    public async Task RF33_P02_Surtir_ConPreciosDelPedido_AjustandoCantidad_YQuedaSurtido()
    {
        var id = await CrearP0121Async();
        CambiarPrecioDeLista("Bistec", 180m);

        using (var op = _entorno.NuevaOperacion())
        {
            var estado = await op.Ventas.SurtirPedidoAsync(id);
            Assert.True(estado.EsExito, estado.MensajeError);
            Assert.Equal("P-0001", estado.Valor.PedidoFolio.ToString());
            Assert.Equal("Taquería Don Beto", estado.Valor.Cliente);
            Assert.Equal(P(1875m), estado.Valor.Total); // Precios del pedido, no los de hoy.

            // P-02: el bistec pesó 5.200 kg; el precio sigue siendo $175.00.
            var ajustado = await op.Ventas.CambiarCantidadAsync(0, 5.2m);
            Assert.Equal(P(910m), ajustado.Valor.Renglones[0].Importe);

            var cobro = await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(2000m), null);
            Assert.True(cobro.EsExito, cobro.MensajeError);
        }

        using var leer = _entorno.NuevaOperacion();
        Assert.Empty(await leer.Pedidos.PendientesAsync());
        var pedido = await leer.Contexto.Pedidos.SingleAsync();
        var venta = await leer.Contexto.Ventas.SingleAsync();
        Assert.Equal(EstadoPedido.Surtido, pedido.Estado);
        Assert.Equal(venta.Id, pedido.VentaId);
        Assert.Equal(pedido.Id, venta.PedidoId);
        Assert.Contains(await leer.Contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.VentaCobrada && b.Detalle.EndsWith("surte el pedido P-0001"));
    }

    [Fact]
    public async Task RF33_SiHayVentaEnCaptura_NoSeSurte()
    {
        var id = await CrearP0121Async();
        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(null, null);
        await op.Ventas.AgregarProductoAsync(_productos["Cecina"], 1m);
        Assert.Equal(
            "Hay una venta en captura con productos. Cóbrala o cancélala antes de surtir el pedido.",
            (await op.Ventas.SurtirPedidoAsync(id)).MensajeError);
    }

    [Fact]
    public async Task RepetirUltimoPedido_ConLosPreciosDeHoy()
    {
        await CrearP0121Async();
        CambiarPrecioDeLista("Molida", 125m);

        using var op = _entorno.NuevaOperacion();
        var repetido = await op.Pedidos.RepetirUltimoAsync(BetoId);
        Assert.True(repetido.EsExito, repetido.MensajeError);
        Assert.Equal(
            [("Bistec", P(175m)), ("Molida", P(125m)), ("Chamorro", P(160m))],
            repetido.Valor.Select(r => (r.Producto, r.Precio)));
        Assert.All(repetido.Valor, r => Assert.Null(r.Id));
        Assert.Equal(P(1890m), PedidoService.Resumir(repetido.Valor).Total);
    }

    [Fact]
    public async Task SinRenglones_NiClienteActivo_NoSeGuarda()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.Equal(
            "Agrega al menos un producto al pedido.",
            (await op.Pedidos.GuardarAsync(new PedidoBorrador(null, BetoId, Local(5, 8), null, []))).MensajeError);

        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");
        Assert.True((await op.Clientes.DarDeBajaAsync(BetoId, null)).EsExito);
        Assert.Equal(
            "Elige un cliente registrado y activo para el pedido.",
            (await op.Pedidos.GuardarAsync(BorradorP0121(Local(5, 8)))).MensajeError);
    }

    [Fact]
    public async Task RN20_ConPedidoPendiente_NoSeDaDeBaja()
    {
        await CrearP0121Async();
        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Don Chuy");
        using var op = _entorno.NuevaOperacion();
        var revision = (await op.Clientes.RevisarBajaAsync(BetoId)).Valor;
        Assert.Equal(1, revision.PedidosPendientes);
        Assert.False(revision.SePuede);
    }

    [Fact]
    public async Task RenglonNuevo_ValidaCantidad_YResumenDelBorrador()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.Equal(
            "125 kg pasa el máximo de 100 kg por renglón. ¿Quisiste escribir 1.250 kg?",
            (await op.Pedidos.RenglonNuevoAsync(BetoId, _productos["Bistec"], 125m)).MensajeError);

        var bistec = (await op.Pedidos.RenglonNuevoAsync(BetoId, _productos["Bistec"], 5m)).Valor;
        var molida = (await op.Pedidos.RenglonNuevoAsync(BetoId, _productos["Molida"], 3m)).Valor;
        Assert.Equal(P(875m), bistec.Importe);
        var resumen = PedidoService.Resumir([bistec, molida]);
        Assert.Equal((2, 8m, P(1235m)), (resumen.Renglones, resumen.Kilos, resumen.Total));

        var corregido = (await op.Pedidos.CambiarCantidadAsync(bistec, 2m)).Valor;
        Assert.Equal((P(175m), P(350m)), (corregido.Precio, corregido.Importe));
    }
}
