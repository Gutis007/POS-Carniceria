using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Ventas de mostrador (RF-16 a RF-29): captura, descuento, cobro, ticket y cancelación.
/// La pantalla nunca calcula precios ni totales: todo pasa por aquí y por el dominio.
/// </summary>
public sealed class VentaService(
    CapturaVenta captura,
    IRepositorioVentas ventas,
    IRepositorioPedidos pedidos,
    IRepositorioClientes clientes,
    IRepositorioCatalogo catalogo,
    IRepositorioTurnos turnos,
    IRepositorioUsuarios usuarios,
    IRepositorioConfiguracion configuracion,
    IGeneradorFolios folios,
    IImpresoraTickets impresora,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    ISesionActual sesion,
    IReloj reloj)
{
    public EstadoVentaDto Estado()
    {
        var venta = Vigente();
        if (venta is null)
        {
            return new EstadoVentaDto(false, null, null, [], Dinero.Cero, Dinero.Cero, null, Dinero.Cero, false, 0m, 0);
        }

        var renglones = venta.Renglones
            .Select((r, i) => new RenglonCapturaDto(i, r.ProductoId, r.NombreProducto, r.Cantidad, r.PrecioUnitario, r.Importe, r.PrecioManual))
            .ToList();
        // RN-13: los kilos y las piezas son solo estadística.
        var kilos = venta.Renglones.Where(r => r.Cantidad.Unidad == UnidadVenta.Kilo).Sum(r => r.Cantidad.Valor);
        var piezas = (int)venta.Renglones.Where(r => r.Cantidad.Unidad == UnidadVenta.Pieza).Sum(r => r.Cantidad.Valor);
        return new EstadoVentaDto(
            true, captura.NombreCliente, captura.NombreTipoCliente, renglones, venta.Subtotal, venta.Descuento, venta.MotivoDescuento,
            venta.Total, venta.ClienteId is not null, kilos, piezas,
            captura.Pedido?.Folio, captura.Pedido?.EntregaLocal, captura.Pedido?.Id);
    }

    /// <summary>F1 Nueva venta (RF-17): con un cliente registrado, con un tipo de cliente o sin ninguno (mostrador).</summary>
    public async Task<Resultado<EstadoVentaDto>> NuevaVentaAsync(int? clienteId, int? tipoClienteId, CancellationToken cancelacion = default)
    {
        if (sesion.UsuarioId is not { } usuarioId)
        {
            return Resultado.Falla<EstadoVentaDto>("sesion.sin-iniciar", "Tu sesión terminó. Vuelve a entrar con tu PIN.");
        }

        var turno = await turnos.ObtenerAbiertoAsync(usuarioId, cancelacion);
        if (turno is null)
        {
            return Resultado.Falla<EstadoVentaDto>("caja.sin-turno", "No tienes un turno abierto. Abre la caja para vender.");
        }

        string? nombreCliente = null;
        if (clienteId is { } id)
        {
            var cliente = await clientes.ObtenerAsync(id, cancelacion);

            // RN-20: un cliente dado de baja no aparece para vender.
            if (cliente is not { Activo: true })
            {
                return Resultado.Falla<EstadoVentaDto>("venta.cliente-inactivo", "Ese cliente está dado de baja. Reactívalo en Clientes o vende sin cliente.");
            }

            nombreCliente = cliente.Nombre;
            tipoClienteId = cliente.TipoClienteId;
        }

        // D-51 (Q-23): sin cliente ni tipo, la venta empieza con el tipo predeterminado (Mostrador).
        tipoClienteId ??= (await configuracion.ObtenerAsync(cancelacion)).TipoClientePredeterminadoId;
        var tipo = tipoClienteId is { } t ? await catalogo.TipoClienteAsync(t, cancelacion) : null;

        captura.Actual = Venta.Iniciar(turno.Id, usuarioId, clienteId, tipo?.Id, reloj.AhoraUtc);
        captura.NombreCliente = nombreCliente;
        captura.NombreTipoCliente = tipo?.Nombre;
        captura.Pedido = null;
        return Resultado.Exito(Estado());
    }

    /// <summary>
    /// RF-33 Surtir: carga el pedido pendiente en Ventas con sus precios fijados (RN-19). La cantidad se
    /// ajusta si el peso real cambia y el precio sigue siendo el del pedido (P-02). Al cobrar, el pedido
    /// queda Surtido y ligado al ticket.
    /// </summary>
    public async Task<Resultado<EstadoVentaDto>> SurtirPedidoAsync(int pedidoId, CancellationToken cancelacion = default)
    {
        if (Vigente() is { Renglones.Count: > 0 })
        {
            return Resultado.Falla<EstadoVentaDto>(
                "venta.captura-ocupada", "Hay una venta en captura con productos. Cóbrala o cancélala antes de surtir el pedido.");
        }

        var pedido = await pedidos.ObtenerAsync(pedidoId, cancelacion);
        if (pedido is not { Estado: EstadoPedido.Pendiente })
        {
            return Resultado.Falla<EstadoVentaDto>("pedido.no-pendiente", "Ese pedido ya no está pendiente.");
        }

        var nueva = await NuevaVentaAsync(pedido.ClienteId, null, cancelacion);
        if (nueva.EsFalla)
        {
            return nueva;
        }

        var venta = captura.Actual!;
        venta.VincularPedido(pedido.Id);
        foreach (var renglon in pedido.Renglones)
        {
            // D-68: si el producto cambió de unidad, el renglón se carga como se pidió.
            var agregado = venta.AgregarRenglonDePedido(renglon, renglon.Cantidad);
            if (agregado.EsFalla)
            {
                captura.Limpiar();
                return Resultado<EstadoVentaDto>.DesdeFalla(agregado);
            }
        }

        captura.Pedido = (pedido.Id, pedido.Folio, reloj.ALocal(pedido.EntregaUtc));
        return Resultado.Exito(Estado());
    }

    /// <summary>Agrega un producto con su precio según RN-01 y su cantidad validada (RN-12).</summary>
    public async Task<Resultado<EstadoVentaDto>> AgregarProductoAsync(int productoId, decimal cantidad, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return SinVenta();
        }

        var producto = await catalogo.ProductoAsync(productoId, cancelacion);
        if (producto is not { Activo: true })
        {
            return Resultado.Falla<EstadoVentaDto>("venta.producto-inactivo", "Ese producto no está activo. Actívalo en Catálogo para venderlo.");
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var cantidadValida = Cantidad.Crear(cantidad, producto.Unidad, config.MaximoKgPorRenglon);
        if (cantidadValida.EsFalla)
        {
            return Resultado<EstadoVentaDto>.DesdeFalla(cantidadValida);
        }

        var precio = await PrecioAsync(venta, producto, cancelacion);
        var agregado = venta.AgregarRenglon(producto.Id, producto.Nombre, cantidadValida.Valor, precio);
        return agregado.EsExito ? Resultado.Exito(Estado()) : Resultado<EstadoVentaDto>.DesdeFalla(agregado);
    }

    // RN-01: precio especial del cliente → lista o porcentaje de su tipo → precio normal.
    /// <summary>
    /// RF-15, D-102: agrega a la venta los renglones de la última compra cobrada del cliente, con las mismas
    /// cantidades y los precios de hoy (RN-01), como "Repetir último pedido". Un precio manual no se repite.
    /// Los productos que ya no están activos o cuya cantidad ya no es válida se omiten y se avisan.
    /// </summary>
    public async Task<Resultado<CompraRepetidaDto>> RepetirUltimaCompraAsync(CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return Resultado<CompraRepetidaDto>.DesdeFalla(SinVenta());
        }

        if (venta.ClienteId is not { } clienteId)
        {
            return Resultado.Falla<CompraRepetidaDto>(
                "venta.repetir-sin-cliente", "Elige primero al cliente con F2 para repetir su última compra.");
        }

        var ultima = await ventas.UltimaCobradaDelClienteAsync(clienteId, cancelacion);
        if (ultima is null)
        {
            return Resultado.Falla<CompraRepetidaDto>("venta.sin-compra-anterior", "Este cliente todavía no tiene compras cobradas.");
        }

        var omitidos = new List<string>();
        foreach (var renglon in ultima.Renglones.ToList())
        {
            var agregado = await AgregarProductoAsync(renglon.ProductoId, renglon.Cantidad.Valor, cancelacion);
            if (agregado.EsFalla)
            {
                omitidos.Add(renglon.NombreProducto);
            }
        }

        if (omitidos.Count == ultima.Renglones.Count)
        {
            return Resultado.Falla<CompraRepetidaDto>(
                "venta.sin-productos", $"Los productos del ticket {ultima.Folio} ya no se pueden vender. Captúralos a mano.");
        }

        return Resultado.Exito(new CompraRepetidaDto(Estado(), ultima.Folio!.Value, omitidos));
    }

    /// <summary>
    /// D-100 y D-101: el escáner agrega 1 pieza del producto con ese código. Si el producto ya está en la venta,
    /// se suma 1 a su renglón en lugar de abrir otro.
    /// </summary>
    public async Task<Resultado<EscaneoVentaDto>> AgregarPorCodigoAsync(string codigo, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return Resultado<EscaneoVentaDto>.DesdeFalla(SinVenta());
        }

        var limpio = ValidadorCodigoBarras.Normalizar(codigo) ?? string.Empty;
        var producto = (await catalogo.ProductosAsync(cancelacion))
            .FirstOrDefault(p => string.Equals(p.CodigoBarras, limpio, StringComparison.OrdinalIgnoreCase));
        if (producto is null)
        {
            return Resultado.Falla<EscaneoVentaDto>(
                "venta.codigo-desconocido",
                $"Ningún producto tiene el código {limpio}. Escanéalo en Catálogo para asignárselo a un producto.");
        }

        if (!producto.Activo)
        {
            return Resultado.Falla<EscaneoVentaDto>("venta.producto-inactivo", $"{producto.Nombre} no está activo. Actívalo en Catálogo para venderlo.");
        }

        // D-110: lo que se vende por kilo se pesa; la pantalla abre la ventana de cantidad.
        if (producto.Unidad == UnidadVenta.Kilo)
        {
            var categoria = await catalogo.CategoriaAsync(producto.CategoriaId, cancelacion);
            var paraVender = new ProductoVentaDto(
                producto.Id, producto.Nombre, producto.CategoriaId, producto.Unidad, await PrecioAsync(venta, producto, cancelacion), producto.Favorito, categoria?.Nombre ?? string.Empty);
            return Resultado.Exito(new EscaneoVentaDto(null, paraVender));
        }

        // D-101: por pieza se agrega 1; si ya está en la venta, se suma a su renglón.
        var existente = venta.Renglones.ToList().FindLastIndex(r => r.ProductoId == producto.Id && r.Cantidad.Unidad == UnidadVenta.Pieza);
        var agregado = existente >= 0
            ? await AjustarPiezasAsync(existente, 1, cancelacion)
            : await AgregarProductoAsync(producto.Id, 1m, cancelacion);
        return agregado.EsExito
            ? Resultado.Exito(new EscaneoVentaDto(agregado.Valor, null))
            : Resultado<EscaneoVentaDto>.DesdeFalla(agregado);
    }

    /// <summary>
    /// D-110: ventana de cantidad. Revisa la cantidad (RN-12) y calcula el importe estimado con el precio del cliente de
    /// la venta (RN-01, RN-02), sin agregar nada. La pantalla nunca hace la cuenta.
    /// </summary>
    public async Task<Resultado<EstimacionRenglonDto>> EstimarAsync(int productoId, decimal cantidad, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return Resultado<EstimacionRenglonDto>.DesdeFalla(SinVenta());
        }

        var producto = await catalogo.ProductoAsync(productoId, cancelacion);
        if (producto is not { Activo: true })
        {
            return Resultado.Falla<EstimacionRenglonDto>("venta.producto-inactivo", "Ese producto no está activo. Actívalo en Catálogo para venderlo.");
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var valida = Cantidad.Crear(cantidad, producto.Unidad, config.MaximoKgPorRenglon);
        if (valida.EsFalla)
        {
            return Resultado<EstimacionRenglonDto>.DesdeFalla(valida);
        }

        var precio = await PrecioAsync(venta, producto, cancelacion);
        return Resultado.Exito(new EstimacionRenglonDto(valida.Valor, precio, CalculadoraVenta.Importe(valida.Valor, precio)));
    }

    /// <summary>
    /// D-101: botones + y − del renglón seleccionado; solo en renglones por pieza. Quitar la última pieza
    /// no se hace aquí: se avisa con <see cref="CodigosVenta.QuitarUltimaPieza"/> para que la pantalla pregunte.
    /// </summary>
    public async Task<Resultado<EstadoVentaDto>> AjustarPiezasAsync(int indice, int cambio, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta || indice < 0 || indice >= venta.Renglones.Count)
        {
            return SinVenta();
        }

        var renglon = venta.Renglones[indice];
        if (renglon.Cantidad.Unidad != UnidadVenta.Pieza)
        {
            return Resultado.Falla<EstadoVentaDto>(
                "venta.piezas-en-kilo",
                $"{renglon.NombreProducto} se vende por kilo. Corrige el peso con Enter sobre el renglón.");
        }

        var nueva = renglon.Cantidad.Valor + cambio;
        if (nueva <= 0m)
        {
            return Resultado.Falla<EstadoVentaDto>(CodigosVenta.QuitarUltimaPieza, $"¿Seguro que desea eliminar el artículo {renglon.NombreProducto}?");
        }

        return await CambiarCantidadAsync(indice, nueva, cancelacion);
    }

    private async Task<Dinero> PrecioAsync(Venta venta, Producto producto, CancellationToken cancelacion)
    {
        var tipo = venta.TipoClienteId is { } t ? await catalogo.TipoClienteAsync(t, cancelacion) : null;
        var deLista = tipo is null
            ? null
            : (await catalogo.PreciosListaAsync(cancelacion)).SingleOrDefault(l => l.TipoClienteId == tipo.Id && l.ProductoId == producto.Id)?.Precio;
        var especial = venta.ClienteId is { } c ? await clientes.PrecioEspecialAsync(c, producto.Id, cancelacion) : null;
        return CalculadoraPrecio.PrecioPorUnidad(producto.PrecioNormal, tipo, deLista, especial);
    }

    /// <summary>
    /// Pestañas y botones de productos de Ventas: solo los activos, con el precio del cliente de la
    /// venta en captura (RN-01). Sin venta, el precio de mostrador.
    /// </summary>
    public Task<CatalogoVentaDto> CatalogoParaVentaAsync(CancellationToken cancelacion = default)
    {
        var venta = Vigente();
        return CatalogoParaAsync(venta?.ClienteId, venta?.TipoClienteId, cancelacion);
    }

    /// <summary>
    /// D-110: productos activos con el precio de ese cliente o tipo de cliente (RN-01), para la búsqueda de Ventas y de
    /// Pedidos. Con cliente y sin tipo se usa el tipo del cliente.
    /// </summary>
    public async Task<CatalogoVentaDto> CatalogoParaAsync(int? clienteId, int? tipoClienteId, CancellationToken cancelacion = default)
    {
        if (clienteId is { } id && tipoClienteId is null)
        {
            tipoClienteId = (await clientes.ObtenerAsync(id, cancelacion))?.TipoClienteId;
        }

        var tipo = tipoClienteId is { } t ? await catalogo.TipoClienteAsync(t, cancelacion) : null;
        var listas = tipo is null
            ? new Dictionary<int, Dinero>()
            : (await catalogo.PreciosListaAsync(cancelacion)).Where(l => l.TipoClienteId == tipo.Id).ToDictionary(l => l.ProductoId, l => l.Precio);
        IReadOnlyDictionary<int, Dinero> especiales = clienteId is { } c
            ? await clientes.PreciosEspecialesAsync(c, cancelacion)
            : new Dictionary<int, Dinero>();

        var nombresCategoria = (await catalogo.CategoriasAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        var productos = (await catalogo.ProductosAsync(cancelacion))
            .Where(p => p.Activo)
            .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new ProductoVentaDto(
                p.Id,
                p.Nombre,
                p.CategoriaId,
                p.Unidad,
                CalculadoraPrecio.PrecioPorUnidad(
                    p.PrecioNormal,
                    tipo,
                    listas.TryGetValue(p.Id, out var l) ? l : null,
                    especiales.TryGetValue(p.Id, out var e) ? e : null),
                p.Favorito,
                nombresCategoria.TryGetValue(p.CategoriaId, out var nombreCategoria) ? nombreCategoria : string.Empty))
            .ToList();

        var categorias = (await catalogo.CategoriasAsync(cancelacion))
            .OrderBy(c => c.Orden)
            .Select(c => new CategoriaVentaDto(c.Id, c.Nombre, productos.Count(p => p.CategoriaId == c.Id)))
            .ToList();
        return new CatalogoVentaDto(categorias, productos);
    }

    /// <summary>F2: los tipos de cliente (Mostrador primero, D-51) y los clientes activos (RN-20).</summary>
    public async Task<IReadOnlyList<OpcionClienteDto>> OpcionesClienteAsync(CancellationToken cancelacion = default)
    {
        var tipos = await catalogo.TiposClienteAsync(cancelacion);
        var nombresTipo = tipos.ToDictionary(t => t.Id, t => t.Nombre);
        var opciones = new List<OpcionClienteDto>();
        opciones.AddRange(tipos.Select(t => new OpcionClienteDto(null, t.Id, t.Nombre, "Tipo de cliente, sin cliente registrado")));
        opciones.AddRange((await clientes.ListarActivosAsync(cancelacion)).Select(c =>
            new OpcionClienteDto(c.Id, c.TipoClienteId, c.Nombre, $"Cliente · {nombresTipo.GetValueOrDefault(c.TipoClienteId)}")));
        return opciones;
    }

    /// <summary>
    /// Ventana 03d: cuánto debe el cliente, cuánto deberá con esta venta, su límite y cuándo vence
    /// (RN-05, RN-09, RF-36). Falla si la venta no tiene un cliente registrado y activo.
    /// </summary>
    public async Task<Resultado<CreditoVentaDto>> EvaluarCreditoAsync(CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return Resultado.Falla<CreditoVentaDto>("venta.sin-venta", "No hay una venta en captura. Empieza una con F1.");
        }

        var cliente = venta.ClienteId is { } id ? await clientes.ObtenerAsync(id, cancelacion) : null;
        var saldo = cliente is null ? Dinero.Cero : await ventas.SaldoClienteAsync(cliente.Id, cancelacion);
        var evaluacion = PoliticaCredito.Evaluar(cliente, saldo, venta.Total);
        if (evaluacion.EsFalla)
        {
            return Resultado<CreditoVentaDto>.DesdeFalla(evaluacion);
        }

        var despues = evaluacion.Valor.SaldoResultante;
        return Resultado.Exito(new CreditoVentaDto(
            cliente!.Nombre,
            captura.NombreTipoCliente,
            cliente.PlazoDias,
            saldo,
            venta.Total,
            despues,
            cliente.LimiteCredito,
            cliente.LimiteCredito - despues,
            ClasificadorCuenta.CalcularVencimiento(reloj.HoyLocal, cliente.PlazoDias),
            evaluacion.Valor.RequiereAutorizacion));
    }

    /// <summary>Billetes fijos de "¿Con cuánto paga el cliente?" (D-50, Q-22). El monto exacto va aparte.</summary>
    public static readonly IReadOnlyList<Dinero> BilletesCobro = [Dinero.Pesos(200m), Dinero.Pesos(500m), Dinero.Pesos(1000m)];

    /// <summary>Cambio mientras se escribe el efectivo recibido; lo calcula el dominio.</summary>
    public static Dinero Cambio(Dinero total, Dinero recibido) => CalculadoraVenta.Cambio(total, recibido);

    public async Task<Resultado<EstadoVentaDto>> CambiarCantidadAsync(int indice, decimal cantidad, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta || indice < 0 || indice >= venta.Renglones.Count)
        {
            return SinVenta();
        }

        var renglon = venta.Renglones[indice];
        var config = await configuracion.ObtenerAsync(cancelacion);
        var nueva = Cantidad.Crear(cantidad, renglon.Cantidad.Unidad, config.MaximoKgPorRenglon);
        if (nueva.EsFalla)
        {
            return Resultado<EstadoVentaDto>.DesdeFalla(nueva);
        }

        var cambio = venta.CambiarCantidad(renglon, nueva.Valor);
        return cambio.EsExito ? Resultado.Exito(Estado()) : Resultado<EstadoVentaDto>.DesdeFalla(cambio);
    }

    /// <summary>
    /// Precio a mano de un renglón (RF-20): siempre con el PIN del Dueño, también al Dueño (sección 7).
    /// Sin <paramref name="autorizoId"/> devuelve <see cref="CodigosVenta.PrecioManualRequiereAutorizacion"/>.
    /// La autorización queda en la bitácora como "Precio manual" (sección 8).
    /// </summary>
    public async Task<Resultado<EstadoVentaDto>> CambiarPrecioAsync(int indice, Dinero precio, int? autorizoId, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta || indice < 0 || indice >= venta.Renglones.Count)
        {
            return SinVenta();
        }

        if (!await EsDuenoActivoAsync(autorizoId, cancelacion))
        {
            var renglon = venta.Renglones[indice];
            return Resultado.Falla<EstadoVentaDto>(
                CodigosVenta.PrecioManualRequiereAutorizacion,
                $"Cambiar el precio de {renglon.NombreProducto} de {renglon.PrecioUnitario} a {precio} necesita el PIN del dueño.");
        }

        var cambio = venta.CambiarPrecioManual(venta.Renglones[indice], precio, autorizoId);
        return cambio.EsExito ? Resultado.Exito(Estado()) : Resultado<EstadoVentaDto>.DesdeFalla(cambio);
    }

    /// <summary>F9 (D-55): las ventas cobradas y canceladas del turno de quien tiene la sesión (RN-17).</summary>
    public async Task<IReadOnlyList<TicketTurnoDto>> TicketsDelTurnoAsync(CancellationToken cancelacion = default)
    {
        var turno = sesion.UsuarioId is { } id ? await turnos.ObtenerAbiertoAsync(id, cancelacion) : null;
        if (turno is null)
        {
            return [];
        }

        var tipos = (await catalogo.TiposClienteAsync(cancelacion)).ToDictionary(t => t.Id, t => t.Nombre);
        var nombres = (await clientes.ListarActivosAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        var lista = new List<TicketTurnoDto>();
        foreach (var venta in await ventas.DelTurnoAsync(turno.Id, cancelacion))
        {
            var cliente = venta.ClienteId is { } c
                ? nombres.GetValueOrDefault(c) ?? (await clientes.ObtenerAsync(c, cancelacion))?.Nombre ?? "Cliente"
                : venta.TipoClienteId is { } t ? tipos.GetValueOrDefault(t, "Mostrador") : "Mostrador";
            lista.Add(new TicketTurnoDto(venta.Id, venta.Folio!.Value, reloj.ALocal(venta.CobradaUtc!.Value), cliente, venta.Total, venta.FormaPago!.Value, venta.Estado));
        }

        return lista;
    }

    /// <summary>Supr Quitar renglón (RF-23): antes de cobrar no pide autorización.</summary>
    public Resultado<EstadoVentaDto> QuitarRenglon(int indice)
    {
        if (Vigente() is not { } venta || indice < 0 || indice >= venta.Renglones.Count)
        {
            return SinVenta();
        }

        var quitado = venta.QuitarRenglon(venta.Renglones[indice]);
        return quitado.EsExito ? Resultado.Exito(Estado()) : Resultado<EstadoVentaDto>.DesdeFalla(quitado);
    }

    /// <summary>
    /// F5 Descuento (RF-19, RN-04). Si pasa del límite y no viene <paramref name="autorizoId"/>, devuelve
    /// <see cref="CodigosVenta.DescuentoRequiereAutorizacion"/> para que la pantalla pida el PIN del Dueño.
    /// </summary>
    public async Task<Resultado<EstadoVentaDto>> AplicarDescuentoAsync(SolicitudDescuento solicitud, int? autorizoId, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return SinVenta();
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var evaluacion = PoliticaDescuento.Evaluar(venta.Subtotal, solicitud, config.LimiteDescuento);
        if (evaluacion.EsFalla)
        {
            return Resultado<EstadoVentaDto>.DesdeFalla(evaluacion);
        }

        if (evaluacion.Valor.RequiereAutorizacion && !await EsDuenoActivoAsync(autorizoId, cancelacion))
        {
            return Resultado.Falla<EstadoVentaDto>(
                CodigosVenta.DescuentoRequiereAutorizacion,
                $"El descuento de {evaluacion.Valor.Monto} pasa del {config.LimiteDescuento} permitido. Pide el PIN del dueño.");
        }

        var aplicado = venta.AplicarDescuento(evaluacion.Valor, autorizoId);
        return aplicado.EsExito ? Resultado.Exito(Estado()) : Resultado<EstadoVentaDto>.DesdeFalla(aplicado);
    }

    public Resultado<EstadoVentaDto> QuitarDescuento()
    {
        if (Vigente() is not { } venta)
        {
            return SinVenta();
        }

        var quitado = venta.QuitarDescuento();
        return quitado.EsExito ? Resultado.Exito(Estado()) : Resultado<EstadoVentaDto>.DesdeFalla(quitado);
    }

    /// <summary>
    /// Cancelar la venta en captura (D-50, Q-21): si ya tiene productos, pide el PIN del Dueño, también
    /// al Dueño (sección 7). Nada se había guardado (D-30); la autorización queda en la bitácora.
    /// Sin <paramref name="autorizoId"/> devuelve <see cref="CodigosVenta.CancelarCapturaRequiereAutorizacion"/>.
    /// </summary>
    public async Task<Resultado<EstadoVentaDto>> CancelarCapturaAsync(int? autorizoId, CancellationToken cancelacion = default)
    {
        if (Vigente() is { Renglones.Count: > 0 } venta && !await EsDuenoActivoAsync(autorizoId, cancelacion))
        {
            return Resultado.Falla<EstadoVentaDto>(
                CodigosVenta.CancelarCapturaRequiereAutorizacion,
                $"Cancelar una venta con {venta.Renglones.Count} producto(s) por {venta.Total} necesita el PIN del dueño.");
        }

        captura.Limpiar();
        return await NuevaVentaAsync(null, null, cancelacion);
    }

    /// <summary>Barra de estado (D-53): folio que tendrá la siguiente venta y hora de apertura del turno.</summary>
    public async Task<BarraEstadoDto> BarraEstadoAsync(CancellationToken cancelacion = default)
    {
        var folio = await folios.ProximoAsync(SerieFolio.Ticket, cancelacion);
        var turno = sesion.UsuarioId is { } id ? await turnos.ObtenerAbiertoAsync(id, cancelacion) : null;
        return new BarraEstadoDto(folio, turno is null ? null : reloj.ALocal(turno.AperturaUtc));
    }

    /// <summary>
    /// F12 Cobrar (RF-21, RF-22, RF-25). La venta y su folio se guardan en una sola transacción; después
    /// se imprime el ticket y, si falla, la venta sigue guardada (P-09).
    /// </summary>
    /// <param name="autorizoCreditoId">Dueño que autorizó pasar el límite de crédito (RF-36), si hizo falta.</param>
    public async Task<Resultado<CobroDto>> CobrarAsync(FormaPago forma, Dinero? recibido, int? autorizoCreditoId, CancellationToken cancelacion = default)
    {
        if (Vigente() is not { } venta)
        {
            return Resultado.Falla<CobroDto>("venta.sin-venta", "No hay una venta en captura. Empieza una con F1.");
        }

        Cliente? cliente = null;
        if (forma == FormaPago.Credito)
        {
            cliente = venta.ClienteId is { } id ? await clientes.ObtenerAsync(id, cancelacion) : null;
            var credito = PoliticaCredito.Evaluar(cliente, cliente is null ? Dinero.Cero : await ventas.SaldoClienteAsync(cliente.Id, cancelacion), venta.Total);
            if (credito.EsFalla)
            {
                return Resultado<CobroDto>.DesdeFalla(credito);
            }

            if (credito.Valor.RequiereAutorizacion && !await EsDuenoActivoAsync(autorizoCreditoId, cancelacion))
            {
                return Resultado.Falla<CobroDto>(
                    CodigosVenta.CreditoRequiereAutorizacion,
                    $"Con esta venta, {cliente!.Nombre} debería {credito.Valor.SaldoResultante} y su límite es {cliente.LimiteCredito}. Pide el PIN del dueño.");
            }
        }

        if (venta.Renglones.Count == 0)
        {
            return Resultado.Falla<CobroDto>("venta.sin-renglones", "Agrega al menos un producto antes de cobrar.");
        }

        // RN-07: el folio sale del contador en la misma transacción que la venta.
        var folio = await folios.SiguienteAsync(SerieFolio.Ticket, cancelacion);
        var cobro = venta.Cobrar(folio, forma, recibido, cliente, reloj.AhoraUtc);
        if (cobro.EsFalla)
        {
            return Resultado<CobroDto>.DesdeFalla(cobro);
        }

        ventas.Agregar(venta);
        if (forma == FormaPago.Credito)
        {
            // RF-34 y RN-09: la cuenta vence a los días de plazo del cliente, contados desde hoy.
            ventas.AgregarCuenta(CuentaPorCobrar.Crear(venta, cliente!, reloj.HoyLocal));
        }

        var surtido = venta.PedidoId is { } idPedido ? await pedidos.ObtenerAsync(idPedido, cancelacion) : null;
        if (surtido is { Estado: not EstadoPedido.Pendiente })
        {
            return Resultado.Falla<CobroDto>("pedido.no-pendiente", $"El pedido {surtido.Folio} ya no está pendiente. Cancela esta venta y revisa el pedido en Inicio.");
        }

        var detalle = $"{folio}, {venta.Total}, {Texto(forma)}" + (surtido is null ? string.Empty : $", surte el pedido {surtido.Folio}");
        bitacora.Registrar(AccionBitacora.VentaCobrada, detalle, autorizoCreditoId);

        // RF-33: la venta y el pedido surtido se guardan juntos; el pedido necesita el Id del ticket.
        await unidadDeTrabajo.EnTransaccionAsync(async () =>
        {
            await unidadDeTrabajo.GuardarAsync(cancelacion);
            if (surtido is not null)
            {
                surtido.MarcarSurtido(venta.Id);
                await unidadDeTrabajo.GuardarAsync(cancelacion);
            }
        }, cancelacion);
        captura.Limpiar();
        captura.UltimaCobrada = (venta.Id, venta.UsuarioId);

        // D-90 (Q-34): al cobrar en efectivo, la impresora abre el cajón de dinero junto con el ticket.
        var (impreso, aviso) = await ImprimirAsync(venta, forma == FormaPago.Efectivo, cancelacion);
        var pago = venta.Pago!;
        return Resultado.Exito(new CobroDto(venta.Id, folio, venta.Total, forma, pago.Recibido, pago.Cambio, impreso, aviso));
    }

    /// <summary>F9 en Ventas: reimprime la última venta que cobró quien tiene la sesión (P-09).</summary>
    public Task<Resultado> ReimprimirUltimaAsync(CancellationToken cancelacion = default) =>
        captura.UltimaCobrada is { } ultima && ultima.UsuarioId == sesion.UsuarioId
            ? ReimprimirAsync(ultima.VentaId, cancelacion)
            : Task.FromResult(Resultado.Falla("ticket.sin-venta", "Todavía no has cobrado una venta para reimprimir su ticket."));

    /// <summary>F9 Reimprimir el ticket de una venta cobrada (P-09).</summary>
    public async Task<Resultado> ReimprimirAsync(int ventaId, CancellationToken cancelacion = default)
    {
        var venta = await ventas.ObtenerAsync(ventaId, cancelacion);
        if (venta is not { Estado: not EstadoVenta.EnCaptura })
        {
            return Resultado.Falla("venta.no-existe", "No encontré esa venta.");
        }

        var (impreso, aviso) = await ImprimirAsync(venta, abrirCajon: false, cancelacion);
        return impreso
            ? Resultado.Exito()
            : Resultado.Falla("ticket.no-impreso", aviso ?? "No hay impresora configurada, así que el ticket no se imprimió. La venta está guardada.");
    }

    /// <summary>Si una venta cobrada se puede cancelar, para no pedir el PIN del dueño en vano (RN-06, D-37).</summary>
    public async Task<Resultado> VerificarCancelacionAsync(int ventaId, CancellationToken cancelacion = default) =>
        Cancelable(await ventas.ObtenerAsync(ventaId, cancelacion));

    private static Resultado Cancelable(Venta? venta)
    {
        if (venta is null)
        {
            return Resultado.Falla("venta.no-existe", "No encontré esa venta.");
        }

        if (venta.Estado == EstadoVenta.Cancelada)
        {
            return Resultado.Falla("venta.ya-cancelada", $"La venta {venta.Folio} ya está cancelada.");
        }

        // D-37: una venta a crédito no se cancela.
        return venta.FormaPago == FormaPago.Credito
            ? Resultado.Falla("venta.cancelar-credito", $"La venta {venta.Folio} es a crédito y las ventas a crédito no se cancelan.")
            : Resultado.Exito();
    }

    /// <summary>RN-06: una venta cobrada solo pasa a Cancelada, con motivo y el PIN del Dueño.</summary>
    public async Task<Resultado> CancelarVentaCobradaAsync(int ventaId, string motivo, int autorizoId, CancellationToken cancelacion = default)
    {
        if (!await EsDuenoActivoAsync(autorizoId, cancelacion))
        {
            return Resultado.Falla("venta.cancelar-sin-autorizacion", "Cancelar una venta cobrada necesita el PIN del dueño.");
        }

        var venta = await ventas.ObtenerAsync(ventaId, cancelacion);
        var cancelable = Cancelable(venta);
        if (cancelable.EsFalla)
        {
            return cancelable;
        }

        var cancelada = venta!.Cancelar(motivo, autorizoId, reloj.AhoraUtc);
        if (cancelada.EsFalla)
        {
            return cancelada;
        }

        bitacora.Registrar(AccionBitacora.VentaCancelada, $"{venta.Folio}, {venta.Total}. Motivo: {venta.MotivoCancelacion}", autorizoId);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    // P-09: la venta ya está guardada; una falla de impresión solo se avisa y queda en la bitácora.
    private async Task<(bool Impreso, string? Aviso)> ImprimirAsync(Venta venta, bool abrirCajon, CancellationToken cancelacion)
    {
        var config = await configuracion.ObtenerAsync(cancelacion);
        var cajero = (await usuarios.ObtenerAsync(venta.UsuarioId, cancelacion))?.Nombre ?? string.Empty;
        var cliente = venta.ClienteId is { } c ? (await clientes.ObtenerAsync(c, cancelacion))?.Nombre : null;
        var pago = venta.Pago!;
        var ticket = new Ticket(
            config.NombreNegocio,
            config.EncabezadoTicket,
            config.PieTicket,
            venta.Folio!.Value,
            reloj.ALocal(venta.CobradaUtc!.Value),
            cajero,
            cliente,
            venta.Renglones.Select(r => new TicketRenglon(r.NombreProducto, r.Cantidad, r.PrecioUnitario, r.Importe)).ToList(),
            venta.Subtotal,
            venta.Descuento,
            venta.Total,
            Texto(pago.FormaPago),
            pago.Recibido,
            pago.Cambio,
            abrirCajon);

        Resultado impresion;
        try
        {
            impresion = await impresora.ImprimirAsync(ticket, cancelacion);
        }
        catch (Exception error)
        {
            impresion = Resultado.Falla("impresora.error", error.Message);
        }

        if (impresion.EsExito)
        {
            return (true, null);
        }

        if (impresion.Errores.Any(e => e.Codigo == CodigosVenta.ImpresoraNoConfigurada))
        {
            return (false, null);
        }

        bitacora.Registrar(AccionBitacora.FallaImpresion, $"{venta.Folio}: {impresion.MensajeError}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return (false, $"La venta {venta.Folio} quedó guardada, pero la impresora no respondió. Revísala y reimprime con F9.");
    }

    private async Task<bool> EsDuenoActivoAsync(int? usuarioId, CancellationToken cancelacion) =>
        usuarioId is { } id && await usuarios.ObtenerAsync(id, cancelacion) is { Rol: Rol.Dueno, Activo: true };

    // La captura es de quien tiene la sesión: si cambió el usuario (otro turno, otra sesión), la venta
    // a medias del anterior se descarta; nunca se guardó (D-30).
    private Venta? Vigente()
    {
        if (captura.Actual is { } venta && venta.UsuarioId != sesion.UsuarioId)
        {
            captura.Limpiar();
        }

        return captura.Actual;
    }

    private static Resultado<EstadoVentaDto> SinVenta() =>
        Resultado.Falla<EstadoVentaDto>("venta.sin-venta", "No hay una venta en captura. Empieza una con F1.");

    public static string Texto(FormaPago forma) => forma switch
    {
        FormaPago.Efectivo => "efectivo",
        FormaPago.Tarjeta => "tarjeta",
        FormaPago.Transferencia => "transferencia",
        _ => "crédito",
    };
}
