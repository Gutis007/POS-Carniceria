using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Tests;

public sealed class VentasTests : IDisposable
{
    private readonly Entorno _entorno = new();
    private readonly Dictionary<string, int> _productos = [];

    public VentasTests()
    {
        using var contexto = _entorno.NuevoContexto();
        var dueno = contexto.Usuarios.Single();
        dueno.FijarPinInicial(ProtectorPin.Proteger("1234"));
        var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
        contexto.Usuarios.Add(ana);
        var res = Categoria.Crear("Res", 1).Valor;
        contexto.Categorias.Add(res);
        contexto.SaveChanges();
        DuenoId = dueno.Id;
        AnaId = ana.Id;

        // Precios normales y de la lista de Taquería del prototipo (venta T-0123).
        var datos = new (string Nombre, UnidadVenta Unidad, decimal Normal, decimal Taqueria)[]
        {
            ("Bistec", UnidadVenta.Kilo, 185m, 175m), ("Molida", UnidadVenta.Kilo, 130m, 120m), ("Chamorro", UnidadVenta.Kilo, 170m, 160m),
            ("Espinazo", UnidadVenta.Kilo, 100m, 95m), ("Pata", UnidadVenta.Kilo, 75m, 70m), ("Salchicha pavo 500 g", UnidadVenta.Pieza, 45m, 43m),
        };
        var taqueria = contexto.TiposCliente.Single(t => t.Nombre == "Taquería");
        TaqueriaId = taqueria.Id;
        foreach (var d in datos)
        {
            var producto = Producto.Crear(d.Nombre, res.Id, d.Unidad, Dinero.Pesos(d.Normal)).Valor;
            contexto.Productos.Add(producto);
            contexto.SaveChanges();
            contexto.PreciosLista.Add(new PrecioLista(taqueria.Id, producto.Id, Dinero.Pesos(d.Taqueria)));
            _productos[d.Nombre] = producto.Id;
        }

        var lengua = Producto.CrearSinPrecio("Lengua", res.Id, UnidadVenta.Kilo).Valor;
        contexto.Productos.Add(lengua);

        var cliente = Cliente.Crear("Taquería Don Beto", taqueria.Id).Valor;
        cliente.CambiarCredito(Dinero.Pesos(5000m), 7);
        contexto.Clientes.Add(cliente);
        contexto.TurnosCaja.Add(TurnoCaja.Abrir(ana.Id, Dinero.Pesos(500m), _entorno.Reloj.AhoraUtc).Valor);
        contexto.SaveChanges();
        _productos["Lengua"] = lengua.Id;
        ClienteId = cliente.Id;

        _entorno.Sesion.Iniciar(ana.Id, Rol.Cajero, "Ana");
    }

    private int DuenoId { get; }

    private int AnaId { get; }

    private int TaqueriaId { get; }

    private int ClienteId { get; }

    public void Dispose() => _entorno.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private async Task<EstadoVentaDto> VentaTaqueriaT0123Async()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Ventas.NuevaVentaAsync(null, TaqueriaId)).EsExito);
        foreach (var (nombre, cantidad) in new[] { ("Bistec", 1.250m), ("Molida", 0.5m), ("Chamorro", 2m), ("Espinazo", 1.5m), ("Pata", 0.8m), ("Salchicha pavo 500 g", 2m) })
        {
            var agregado = await op.Ventas.AgregarProductoAsync(_productos[nombre], cantidad);
            Assert.True(agregado.EsExito, agregado.MensajeError);
        }

        return op.Ventas.Estado();
    }

    [Fact]
    public async Task RF15_RepetirUltimaCompra_MismasCantidades_PreciosDeHoy_YOmiteLoQueYaNoSeVende()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("venta.repetir-sin-cliente", (await NuevaYRepetir(op, null)).Errores[0].Codigo);
            Assert.Equal("venta.sin-compra-anterior", (await NuevaYRepetir(op, ClienteId)).Errores[0].Codigo);

            Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 2.5m)).EsExito);
            Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Molida"], 1m)).EsExito);
            Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Salchicha pavo 500 g"], 3m)).EsExito);
            Assert.True((await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(1000m), null)).EsExito);
        }

        // Después de la compra suben el bistec en la lista de Taquería y se desactiva la molida.
        await using (var contexto = _entorno.NuevoContexto())
        {
            var lista = await contexto.PreciosLista.SingleAsync(l => l.TipoClienteId == TaqueriaId && l.ProductoId == _productos["Bistec"]);
            lista.CambiarPrecio(P(180m));
            (await contexto.Productos.SingleAsync(p => p.Id == _productos["Molida"])).Desactivar();
            await contexto.SaveChangesAsync();
        }

        using var op2 = _entorno.NuevaOperacion();
        var repetida = await NuevaYRepetir(op2, ClienteId);
        Assert.True(repetida.EsExito, repetida.MensajeError);
        Assert.Equal(["Molida"], repetida.Valor.Omitidos);
        var renglones = repetida.Valor.Estado.Renglones;
        Assert.Equal(2, renglones.Count);
        Assert.Equal((2.5m, P(180m)), (renglones[0].Cantidad.Valor, renglones[0].PrecioUnitario)); // RN-01 con el precio de hoy.
        Assert.Equal((3m, P(43m)), (renglones[1].Cantidad.Valor, renglones[1].PrecioUnitario));
    }

    private static async Task<PosPrincesa.Dominio.Errores.Resultado<CompraRepetidaDto>> NuevaYRepetir(Operacion op, int? clienteId)
    {
        Assert.True((await op.Ventas.NuevaVentaAsync(clienteId, null)).EsExito);
        return await op.Ventas.RepetirUltimaCompraAsync();
    }

    private async Task AsignarCodigoASalchichaAsync()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Catalogo.AsignarCodigoBarrasAsync(_productos["Salchicha pavo 500 g"], "7501234567890")).EsExito);
    }

    [Fact]
    public async Task D110_EscanearPorPieza_AgregaUna_YElSegundoSumaAlMismoRenglon()
    {
        await AsignarCodigoASalchichaAsync();
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Ventas.NuevaVentaAsync(null, null)).EsExito);
        Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1m)).EsExito);

        var primero = await op.Ventas.AgregarPorCodigoAsync("7501234567890");
        Assert.True(primero.EsExito, primero.MensajeError);
        var segundo = await op.Ventas.AgregarPorCodigoAsync(" 7501234567890 ");
        Assert.True(segundo.EsExito, segundo.MensajeError);

        Assert.Null(segundo.Valor.PideCantidad);
        Assert.Equal(2, segundo.Valor.Estado!.Renglones.Count);
        var salchicha = segundo.Valor.Estado.Renglones[1];
        Assert.Equal(2m, salchicha.Cantidad.Valor);
        Assert.Equal(P(90m), salchicha.Importe);
    }

    [Fact]
    public async Task D110_EscanearPorKilo_NoAgrega_PideLaCantidadConElPrecioDelCliente()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Catalogo.AsignarCodigoBarrasAsync(_productos["Bistec"], "B1")).EsExito); // D-109: también por kilo.
        Assert.True((await op.Ventas.NuevaVentaAsync(null, TaqueriaId)).EsExito);

        var escaneo = await op.Ventas.AgregarPorCodigoAsync("b1");
        Assert.True(escaneo.EsExito, escaneo.MensajeError);
        Assert.Null(escaneo.Valor.Estado);
        var producto = escaneo.Valor.PideCantidad!;
        Assert.Equal(("Bistec", P(175m), "Res"), (producto.Nombre, producto.Precio, producto.Categoria)); // RN-01: lista de Taquería.
        Assert.Empty(op.Ventas.Estado().Renglones);
    }

    [Fact]
    public async Task D110_Estimar_ValidaLaCantidad_YCalculaElImporte_SinAgregar()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Ventas.NuevaVentaAsync(null, TaqueriaId)).EsExito);

        var estimacion = await op.Ventas.EstimarAsync(_productos["Bistec"], 0.333m);
        Assert.True(estimacion.EsExito, estimacion.MensajeError);
        Assert.Equal((P(175m), P(58.28m)), (estimacion.Valor.PrecioUnitario, estimacion.Valor.Importe)); // RN-02: 0.333 × 175 = 58.275 → 58.28.
        Assert.Empty(op.Ventas.Estado().Renglones);

        Assert.True((await op.Ventas.EstimarAsync(_productos["Bistec"], 100.001m)).EsFalla); // RN-12.
        Assert.True((await op.Ventas.EstimarAsync(_productos["Salchicha pavo 500 g"], 1.5m)).EsFalla);
    }

    [Fact]
    public async Task D110_CatalogoParaCliente_PreciosDeSuTipo_YCategoria()
    {
        using var op = _entorno.NuevaOperacion();
        var catalogo = await op.Ventas.CatalogoParaAsync(ClienteId, null);
        var bistec = catalogo.Productos.Single(p => p.Nombre == "Bistec");
        Assert.Equal((P(175m), "Res"), (bistec.Precio, bistec.Categoria)); // El cliente es de Taquería.
        Assert.DoesNotContain(catalogo.Productos, p => p.Nombre == "Lengua"); // Inactivo.
    }

    [Fact]
    public async Task D100_CodigoQueNadieTiene_DiceQueHacer()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Ventas.NuevaVentaAsync(null, null)).EsExito);
        var resultado = await op.Ventas.AgregarPorCodigoAsync("0000111");
        Assert.Equal("Ningún producto tiene el código 0000111. Escanéalo en Catálogo para asignárselo a un producto.", resultado.MensajeError);
        Assert.Empty(op.Ventas.Estado().Renglones);
    }

    [Fact]
    public async Task D101_MasYMenos_SoloEnPiezas_YLaUltimaPiezaPreguntaAntesDeQuitar()
    {
        using var op = _entorno.NuevaOperacion();
        Assert.True((await op.Ventas.NuevaVentaAsync(null, null)).EsExito);
        Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1.25m)).EsExito);
        Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Salchicha pavo 500 g"], 1m)).EsExito);

        Assert.Equal("venta.piezas-en-kilo", (await op.Ventas.AjustarPiezasAsync(0, 1)).Errores[0].Codigo);

        var mas = await op.Ventas.AjustarPiezasAsync(1, 1);
        Assert.Equal(2m, mas.Valor.Renglones[1].Cantidad.Valor);
        var menos = await op.Ventas.AjustarPiezasAsync(1, -1);
        Assert.Equal(1m, menos.Valor.Renglones[1].Cantidad.Valor);

        var ultima = await op.Ventas.AjustarPiezasAsync(1, -1);
        Assert.Equal(CodigosVenta.QuitarUltimaPieza, ultima.Errores[0].Codigo);
        Assert.Equal("¿Seguro que desea eliminar el artículo Salchicha pavo 500 g?", ultima.MensajeError);
        Assert.Equal(2, op.Ventas.Estado().Renglones.Count); // No se quitó: la pantalla pregunta primero.
    }

    [Fact]
    public async Task Prototipo_T0123_Taqueria_SeCobraConFolioYCambio()
    {
        var estado = await VentaTaqueriaT0123Async();
        Assert.Equal(P(883.25m), estado.Total);
        Assert.Equal("Taquería", estado.TipoCliente);

        using (var op = _entorno.NuevaOperacion())
        {
            var cobro = await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(1000m), null);
            Assert.True(cobro.EsExito, cobro.MensajeError);
            Assert.Equal("T-0001", cobro.Valor.Folio.ToString());
            Assert.Equal(P(116.75m), cobro.Valor.Cambio);
            Assert.True(cobro.Valor.TicketImpreso);
            Assert.False(op.Ventas.Estado().HayVenta); // La captura queda limpia.
        }

        using var leer = _entorno.NuevoContexto();
        var venta = await leer.Ventas.Include(v => v.Renglones).SingleAsync();
        Assert.Equal(EstadoVenta.Cobrada, venta.Estado);
        Assert.Equal(6, venta.Renglones.Count);
        Assert.Contains(await leer.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.VentaCobrada && b.Detalle == "T-0001, $883.25, efectivo");
        var ticket = Assert.Single(_entorno.Impresora.Impresos);
        Assert.Equal("Ana", ticket.Cajero);
        Assert.True(ticket.AbrirCajon); // D-90: cobro en efectivo.

        using var reimprimir = _entorno.NuevaOperacion();
        Assert.True((await reimprimir.Ventas.ReimprimirUltimaAsync()).EsExito);
        Assert.False(_entorno.Impresora.Impresos[1].AbrirCajon); // Reimprimir no abre el cajón.
    }

    [Fact]
    public async Task RN01_PrecioEspecialDelCliente_GanaSobreLaLista()
    {
        using (var contexto = _entorno.NuevoContexto())
        {
            contexto.PreciosEspeciales.Add(new PrecioEspecial(ClienteId, _productos["Bistec"], P(170m)));
            contexto.SaveChanges();
        }

        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(ClienteId, null);
        var estado = (await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1m)).Valor;
        Assert.Equal(P(170m), estado.Renglones.Single().PrecioUnitario);
        Assert.Equal("Taquería Don Beto", estado.Cliente);

        var molida = (await op.Ventas.AgregarProductoAsync(_productos["Molida"], 1m)).Valor;
        Assert.Equal(P(120m), molida.Renglones[1].PrecioUnitario); // Sin especial: lista de Taquería.
    }

    [Fact]
    public async Task RN01_SinClienteNiTipo_UsaPrecioNormal()
    {
        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(null, null);
        Assert.Equal(P(185m), (await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1m)).Valor.Renglones.Single().PrecioUnitario);
    }

    [Fact]
    public async Task RN12_CantidadInvalida_NoSeAgrega_YProductoInactivoTampoco()
    {
        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(null, null);

        var sobreMaximo = await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 125m);
        Assert.Equal("125 kg pasa el máximo de 100 kg por renglón. ¿Quisiste escribir 1.250 kg?", sobreMaximo.MensajeError);
        Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Salchicha pavo 500 g"], 1.5m)).EsFalla);
        Assert.True((await op.Ventas.AgregarProductoAsync(_productos["Lengua"], 1m)).EsFalla);
        Assert.Empty(op.Ventas.Estado().Renglones);
    }

    [Fact]
    public async Task RN04_DescuentoSobreElLimite_PidePinDelDueno_YQuedaEnBitacora()
    {
        await VentaTaqueriaT0123Async();
        var solicitud = new SolicitudDescuento(TipoDescuento.Porcentaje, 15m, "Cliente frecuente");

        using (var op = _entorno.NuevaOperacion())
        {
            var sinPin = await op.Ventas.AplicarDescuentoAsync(solicitud, autorizoId: null);
            Assert.Equal(CodigosVenta.DescuentoRequiereAutorizacion, sinPin.Errores.Single().Codigo);

            // Un cajero no puede autorizar, aunque mande su propio Id.
            Assert.True((await op.Ventas.AplicarDescuentoAsync(solicitud, AnaId)).EsFalla);

            Assert.True((await op.Autorizacion.AutorizarAsync("9999", AccionBitacora.DescuentoRechazado, "15 %")).EsFalla);
            var autorizo = await op.Autorizacion.AutorizarAsync("1234", AccionBitacora.DescuentoAutorizado, "15 %");
            Assert.Equal(DuenoId, autorizo.Valor);

            var conPin = await op.Ventas.AplicarDescuentoAsync(solicitud, autorizo.Valor);
            Assert.True(conPin.EsExito);
            Assert.Equal(P(132.49m), conPin.Valor.Descuento);
            Assert.Equal(P(750.76m), conPin.Valor.Total);
        }

        using var leer = _entorno.NuevoContexto();
        var bitacora = await leer.Bitacora.ToListAsync();
        Assert.Contains(bitacora, b => b.Accion == AccionBitacora.DescuentoRechazado && b.Detalle.StartsWith("Autorización negada") && b.UsuarioId == AnaId);
        Assert.Contains(bitacora, b => b.Accion == AccionBitacora.DescuentoAutorizado && b.AutorizoId == DuenoId && b.UsuarioId == AnaId);
    }

    [Fact]
    public async Task RN04_DescuentoJustoEnElLimite_NoPidePin()
    {
        await VentaTaqueriaT0123Async();
        using var op = _entorno.NuevaOperacion();
        var descuento = await op.Ventas.AplicarDescuentoAsync(new SolicitudDescuento(TipoDescuento.Porcentaje, 10m, "Promoción"), null);
        Assert.True(descuento.EsExito);
        Assert.Equal(P(88.33m), descuento.Valor.Descuento);
    }

    [Fact]
    public async Task RN05_CreditoSinCliente_NoSeCobra()
    {
        await VentaTaqueriaT0123Async();
        using var op = _entorno.NuevaOperacion();
        var cobro = await op.Ventas.CobrarAsync(FormaPago.Credito, null, null);
        Assert.Equal("Para vender a crédito elige un cliente registrado.", cobro.MensajeError);
        Assert.True(op.Ventas.Estado().HayVenta);
    }

    [Fact]
    public async Task RF34_CreditoConCliente_CreaCuentaPorCobrarConVencimiento()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Ventas.NuevaVentaAsync(ClienteId, null);
            await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 5m);
            var cobro = await op.Ventas.CobrarAsync(FormaPago.Credito, null, null);
            Assert.True(cobro.EsExito, cobro.MensajeError);
        }

        using var leer = _entorno.NuevoContexto();
        var cuenta = await leer.CuentasPorCobrar.SingleAsync();
        Assert.Equal(P(875m), cuenta.Saldo);
        Assert.Equal("T-0001", cuenta.FolioVenta.ToString());
        Assert.Equal(new DateOnly(2026, 11, 11), cuenta.Vencimiento); // 4 nov + 7 días (RN-09).
        Assert.Equal((await leer.Ventas.SingleAsync()).Id, cuenta.VentaId);
    }

    [Fact]
    public async Task RF36_CreditoSobreElLimite_PidePinDelDueno()
    {
        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(ClienteId, null);
        await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 30m); // 30 × 175 = 5,250 > 5,000

        var sinPin = await op.Ventas.CobrarAsync(FormaPago.Credito, null, null);
        Assert.Equal(CodigosVenta.CreditoRequiereAutorizacion, sinPin.Errores.Single().Codigo);

        var conPin = await op.Ventas.CobrarAsync(FormaPago.Credito, null, DuenoId);
        Assert.True(conPin.EsExito, conPin.MensajeError);
    }

    [Fact]
    public async Task P09_SiLaImpresoraFalla_LaVentaQuedaGuardada_YSeReimprime()
    {
        await VentaTaqueriaT0123Async();
        _entorno.Impresora.Falla = true;

        int ventaId;
        using (var op = _entorno.NuevaOperacion())
        {
            var cobro = await op.Ventas.CobrarAsync(FormaPago.Tarjeta, null, null);
            Assert.True(cobro.EsExito);
            Assert.False(cobro.Valor.TicketImpreso);
            Assert.Contains("reimprime con F9", cobro.Valor.AvisoImpresion);
            ventaId = (await op.Contexto.Ventas.SingleAsync()).Id;
        }

        using (var leer = _entorno.NuevoContexto())
        {
            Assert.Equal(EstadoVenta.Cobrada, (await leer.Ventas.SingleAsync()).Estado);
            Assert.Contains(await leer.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.FallaImpresion);
        }

        _entorno.Impresora.Falla = false;
        using var otra = _entorno.NuevaOperacion();
        Assert.True((await otra.Ventas.ReimprimirAsync(ventaId)).EsExito);
        Assert.Equal("T-0001", Assert.Single(_entorno.Impresora.Impresos).Folio.ToString());
    }

    [Fact]
    public async Task RN06_CancelarVentaCobrada_PidePinDelDueno()
    {
        await VentaTaqueriaT0123Async();
        int ventaId;
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(1000m), null);
            ventaId = (await op.Contexto.Ventas.SingleAsync()).Id;
        }

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Ventas.CancelarVentaCobradaAsync(ventaId, "Error de captura", AnaId)).EsFalla);
            Assert.True((await op.Ventas.CancelarVentaCobradaAsync(ventaId, "Error de captura", DuenoId)).EsExito);
        }

        using var leer = _entorno.NuevoContexto();
        Assert.Equal(EstadoVenta.Cancelada, (await leer.Ventas.SingleAsync()).Estado);
        Assert.Contains(await leer.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.VentaCancelada && b.AutorizoId == DuenoId);
    }

    [Fact]
    public async Task D37_CancelarVentaACredito_NoSePermite()
    {
        int ventaId;
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Ventas.NuevaVentaAsync(ClienteId, null);
            await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1m);
            await op.Ventas.CobrarAsync(FormaPago.Credito, null, null);
            ventaId = (await op.Contexto.Ventas.SingleAsync()).Id;
        }

        using var otra = _entorno.NuevaOperacion();
        Assert.Equal(
            "La venta T-0001 es a crédito y las ventas a crédito no se cancelan.",
            (await otra.Ventas.CancelarVentaCobradaAsync(ventaId, "Error", DuenoId)).MensajeError);
    }

    [Fact]
    public async Task RN07_SiElCobroNoProcede_ElFolioNoSeConsume()
    {
        await VentaTaqueriaT0123Async();
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(500m), null)).EsFalla); // Efectivo insuficiente.
        }

        using (var op = _entorno.NuevaOperacion())
        {
            var cobro = await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(883.25m), null);
            Assert.Equal("T-0001", cobro.Valor.Folio.ToString());
        }
    }

    [Fact]
    public async Task SinTurnoAbierto_NoSeVende()
    {
        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Dueño");
        using var op = _entorno.NuevaOperacion();
        var venta = await op.Ventas.NuevaVentaAsync(null, null);
        Assert.Equal("No tienes un turno abierto. Abre la caja para vender.", venta.MensajeError);
    }

    [Fact]
    public async Task RF23_QuitarRenglon_AntesDeCobrar()
    {
        await VentaTaqueriaT0123Async();
        using var op = _entorno.NuevaOperacion();
        var estado = op.Ventas.QuitarRenglon(5);
        Assert.Equal(5, estado.Valor.Renglones.Count);
        Assert.Equal(P(797.25m), estado.Valor.Total);
    }

    [Fact]
    public async Task RN01_CatalogoParaVenta_MuestraElPrecioDelClienteDeLaVenta()
    {
        using (var contexto = _entorno.NuevoContexto())
        {
            contexto.PreciosEspeciales.Add(new PrecioEspecial(ClienteId, _productos["Bistec"], P(170m)));
            contexto.SaveChanges();
        }

        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(null, null);
        var mostrador = await op.Ventas.CatalogoParaVentaAsync();
        Assert.Equal(P(185m), mostrador.Productos.Single(p => p.Nombre == "Bistec").Precio);
        Assert.DoesNotContain(mostrador.Productos, p => p.Nombre == "Lengua"); // Inactivo, sin precio.
        Assert.Equal(6, Assert.Single(mostrador.Categorias).Productos);

        await op.Ventas.NuevaVentaAsync(null, TaqueriaId);
        Assert.Equal(P(175m), (await op.Ventas.CatalogoParaVentaAsync()).Productos.Single(p => p.Nombre == "Bistec").Precio);

        await op.Ventas.NuevaVentaAsync(ClienteId, null);
        var cliente = await op.Ventas.CatalogoParaVentaAsync();
        Assert.Equal(P(170m), cliente.Productos.Single(p => p.Nombre == "Bistec").Precio);
        Assert.Equal(P(120m), cliente.Productos.Single(p => p.Nombre == "Molida").Precio);
    }

    [Fact]
    public async Task RF17_OpcionesDeCliente_TiposYClientesActivos()
    {
        using var op = _entorno.NuevaOperacion();
        var opciones = await op.Ventas.OpcionesClienteAsync();

        Assert.Equal("Mostrador", opciones[0].Nombre); // D-51: ya no hay "sin cliente".
        Assert.Null(opciones[0].ClienteId);
        Assert.DoesNotContain(opciones, o => o.ClienteId is null && o.TipoClienteId is null);
        Assert.Contains(opciones, o => o.TipoClienteId == TaqueriaId && o.ClienteId is null);
        Assert.Contains(opciones, o => o.ClienteId == ClienteId && o.Detalle == "Cliente · Taquería");
    }

    [Fact]
    public async Task RN13_EstadoDeLaVenta_SumaKilosYPiezas()
    {
        var estado = await VentaTaqueriaT0123Async();
        Assert.Equal(6.050m, estado.Kilos);
        Assert.Equal(2, estado.Piezas);
        Assert.False(estado.TieneCliente);
    }

    [Fact]
    public void D50_BilletesDelCobro_SonFijos()
    {
        Assert.Equal([P(200m), P(500m), P(1000m)], VentaService.BilletesCobro);
    }

    [Fact]
    public void Cambio_LoCalculaElDominio()
    {
        Assert.Equal(P(116.75m), VentaService.Cambio(P(883.25m), P(1000m)));
        Assert.Equal(P(-83.25m), VentaService.Cambio(P(883.25m), P(800m)));
    }

    [Fact]
    public async Task RF36_EvaluarCredito_SaldoLimiteYVencimiento()
    {
        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(null, TaqueriaId);
        await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1m);
        Assert.True((await op.Ventas.EvaluarCreditoAsync()).EsFalla); // RN-05: sin cliente no hay crédito.

        await op.Ventas.NuevaVentaAsync(ClienteId, null);
        await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 2m);
        var credito = (await op.Ventas.EvaluarCreditoAsync()).Valor;
        Assert.Equal("Taquería Don Beto", credito.Cliente);
        Assert.Equal(P(0m), credito.SaldoActual);
        Assert.Equal(P(350m), credito.SaldoDespues);
        Assert.Equal(P(4650m), credito.DisponibleDespues);
        Assert.Equal(new DateOnly(2026, 11, 11), credito.Vencimiento); // RN-09: hoy + 7 días.
        Assert.False(credito.RequiereAutorizacion);
    }

    [Fact]
    public async Task D30_LaVentaACapturaEsDeQuienTieneLaSesion()
    {
        await VentaTaqueriaT0123Async();

        // Entra otra persona: la venta a medias de Ana no le aparece.
        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Dueño");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.False(op.Ventas.Estado().HayVenta);
        }

        _entorno.Sesion.Iniciar(AnaId, Rol.Cajero, "Ana");
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.False(op.Ventas.Estado().HayVenta); // Se descartó; nunca se guardó.
        }
    }

    [Fact]
    public async Task P09_F9_ReimprimeLaUltimaVentaDeQuienTieneLaSesion()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("Todavía no has cobrado una venta para reimprimir su ticket.", (await op.Ventas.ReimprimirUltimaAsync()).MensajeError);
        }

        await VentaTaqueriaT0123Async();
        using (var op = _entorno.NuevaOperacion())
        {
            Assert.True((await op.Ventas.CobrarAsync(FormaPago.Tarjeta, null, null)).EsExito);
            Assert.True((await op.Ventas.ReimprimirUltimaAsync()).EsExito);
        }

        Assert.Equal(2, _entorno.Impresora.Impresos.Count);

        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Dueño");
        using var otra = _entorno.NuevaOperacion();
        Assert.True((await otra.Ventas.ReimprimirUltimaAsync()).EsFalla);
    }

    [Fact]
    public async Task D51_LaVentaEmpiezaConElTipoMostrador()
    {
        using var op = _entorno.NuevaOperacion();
        var estado = (await op.Ventas.NuevaVentaAsync(null, null)).Valor;
        Assert.Equal("Mostrador", estado.TipoCliente);
        Assert.Null(estado.Cliente);
    }

    [Fact]
    public async Task D50_CancelarVentaSinCobrar_ConProductos_PidePinDelDueno()
    {
        await VentaTaqueriaT0123Async();
        using (var op = _entorno.NuevaOperacion())
        {
            var sinPin = await op.Ventas.CancelarCapturaAsync(null);
            Assert.Equal(CodigosVenta.CancelarCapturaRequiereAutorizacion, Assert.Single(sinPin.Errores).Codigo);
            Assert.True(op.Ventas.Estado().HayVenta);
            Assert.Equal(6, op.Ventas.Estado().Renglones.Count);

            Assert.True((await op.Ventas.CancelarCapturaAsync(AnaId)).EsFalla); // Una cajera no autoriza.

            var cancelada = await op.Ventas.CancelarCapturaAsync(DuenoId);
            Assert.True(cancelada.EsExito, cancelada.MensajeError);
            Assert.Empty(cancelada.Valor.Renglones);
            Assert.Equal("Mostrador", cancelada.Valor.TipoCliente); // Empieza otra venta (D-51).
        }

        using var leer = _entorno.NuevoContexto();
        Assert.Empty(await leer.Ventas.ToListAsync()); // Nada se guardó (D-30).
    }

    [Fact]
    public async Task D50_CancelarVentaSinProductos_NoPidePin()
    {
        using var op = _entorno.NuevaOperacion();
        await op.Ventas.NuevaVentaAsync(null, TaqueriaId);
        Assert.True((await op.Ventas.CancelarCapturaAsync(null)).EsExito);
    }

    [Fact]
    public async Task D53_BarraDeEstado_FolioSiguienteYCajaAbierta()
    {
        using (var op = _entorno.NuevaOperacion())
        {
            var barra = await op.Ventas.BarraEstadoAsync();
            Assert.Equal("T-0001", barra.SiguienteFolio.ToString());
            Assert.Equal(new DateTime(2026, 11, 4, 8, 0, 0), barra.CajaAbiertaLocal);
        }

        await VentaTaqueriaT0123Async();
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Ventas.CobrarAsync(FormaPago.Tarjeta, null, null);
            Assert.Equal("T-0002", (await op.Ventas.BarraEstadoAsync()).SiguienteFolio.ToString());
        }
    }

    [Fact]
    public async Task RF20_PrecioManual_SiemprePidePinDelDueno()
    {
        await VentaTaqueriaT0123Async();
        using var op = _entorno.NuevaOperacion();

        var sinPin = await op.Ventas.CambiarPrecioAsync(0, P(160m), null);
        Assert.Equal(CodigosVenta.PrecioManualRequiereAutorizacion, Assert.Single(sinPin.Errores).Codigo);
        Assert.Equal("Cambiar el precio de Bistec de $175.00 a $160.00 necesita el PIN del dueño.", sinPin.MensajeError);
        Assert.True((await op.Ventas.CambiarPrecioAsync(0, P(160m), AnaId)).EsFalla);

        var cambio = await op.Ventas.CambiarPrecioAsync(0, P(160m), DuenoId);
        Assert.True(cambio.EsExito, cambio.MensajeError);
        var bistec = cambio.Valor.Renglones[0];
        Assert.True(bistec.PrecioManual);
        Assert.Equal(P(200m), bistec.Importe); // RN-02: 1.250 kg × $160.00.
        Assert.Equal(P(864.50m), cambio.Valor.Total);
    }

    [Fact]
    public async Task RF23_CorregirCantidad_SinAutorizacion()
    {
        await VentaTaqueriaT0123Async();
        using var op = _entorno.NuevaOperacion();
        var cambio = await op.Ventas.CambiarCantidadAsync(0, 2m);
        Assert.True(cambio.EsExito, cambio.MensajeError);
        Assert.Equal(P(350m), cambio.Valor.Renglones[0].Importe);
        Assert.True((await op.Ventas.CambiarCantidadAsync(5, 1.5m)).EsFalla); // RN-12: piezas enteras.
    }

    [Fact]
    public async Task D55_TicketsDelTurno_YVerificarCancelacion()
    {
        await VentaTaqueriaT0123Async();
        using (var op = _entorno.NuevaOperacion())
        {
            await op.Ventas.CobrarAsync(FormaPago.Efectivo, P(1000m), null);
            await op.Ventas.NuevaVentaAsync(ClienteId, null);
            await op.Ventas.AgregarProductoAsync(_productos["Bistec"], 1m);
            await op.Ventas.CobrarAsync(FormaPago.Credito, null, null);
        }

        int contado;
        int credito;
        using (var op = _entorno.NuevaOperacion())
        {
            var tickets = await op.Ventas.TicketsDelTurnoAsync();
            Assert.Equal(["T-0002", "T-0001"], tickets.Select(t => t.Folio.ToString()));
            Assert.Equal("Taquería Don Beto", tickets[0].Cliente);
            Assert.Equal("Taquería", tickets[1].Cliente);
            Assert.Equal(new DateTime(2026, 11, 4, 8, 0, 0), tickets[1].HoraLocal);
            credito = tickets[0].VentaId;
            contado = tickets[1].VentaId;

            Assert.Equal("La venta T-0002 es a crédito y las ventas a crédito no se cancelan.", (await op.Ventas.VerificarCancelacionAsync(credito)).MensajeError);
            Assert.True((await op.Ventas.VerificarCancelacionAsync(contado)).EsExito);
            Assert.True((await op.Ventas.CancelarVentaCobradaAsync(contado, "Error de captura", DuenoId)).EsExito);
        }

        using (var op = _entorno.NuevaOperacion())
        {
            Assert.Equal("La venta T-0001 ya está cancelada.", (await op.Ventas.VerificarCancelacionAsync(contado)).MensajeError);
            Assert.Equal(EstadoVenta.Cancelada, (await op.Ventas.TicketsDelTurnoAsync()).Single(t => t.VentaId == contado).Estado);
        }

        // RN-17: otra persona, en otro turno, no ve estos tickets.
        _entorno.Sesion.Iniciar(DuenoId, Rol.Dueno, "Dueño");
        using var otra = _entorno.NuevaOperacion();
        Assert.Empty(await otra.Ventas.TicketsDelTurnoAsync());
    }
}
