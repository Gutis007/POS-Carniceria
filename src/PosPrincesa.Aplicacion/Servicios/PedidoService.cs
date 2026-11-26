using System.Globalization;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Pedidos (RF-30 a RF-32): alta, edición y cancelación. El precio de cada renglón se fija al
/// capturarlo (RN-19); al editar, un renglón nuevo toma el precio de hoy (P-01). Surtir vive en
/// <see cref="VentaService"/> (RF-33). Cajero y Dueño pueden hacer todo (sección 7).
/// </summary>
public sealed class PedidoService(
    IRepositorioPedidos pedidos,
    IRepositorioClientes clientes,
    IRepositorioCatalogo catalogo,
    IRepositorioConfiguracion configuracion,
    IGeneradorFolios folios,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    ISesionActual sesion,
    IReloj reloj)
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    /// <summary>Inicio (RF-48): pendientes por fecha de entrega, clasificados con RN-08.</summary>
    public async Task<IReadOnlyList<PedidoPendienteDto>> PendientesAsync(CancellationToken cancelacion = default)
    {
        var nombres = (await clientes.ListarTodosAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        var ahora = reloj.AhoraLocal;
        return (await pedidos.PendientesAsync(cancelacion))
            .Select(p =>
            {
                var entrega = reloj.ALocal(p.EntregaUtc);
                return new PedidoPendienteDto(
                    p.Id, p.Folio, p.ClienteId, nombres.GetValueOrDefault(p.ClienteId, string.Empty), entrega,
                    ClasificadorPedido.Clasificar(entrega, ahora), Detalle(p), p.Total);
            })
            .ToList();
    }

    /// <summary>Pantalla 07: pedido nuevo, con el folio que tendrá al guardarse.</summary>
    public async Task<PedidoEdicionDto> NuevoAsync(int? clienteId, CancellationToken cancelacion = default)
    {
        var folio = await folios.ProximoAsync(SerieFolio.Pedido, cancelacion);
        var (nombre, lista) = clienteId is { } id ? await DescribirClienteAsync(id, cancelacion) : (null, null);

        // Mañana a las 08:00, para no proponer una entrega que ya pasó; la cajera la cambia.
        var entrega = reloj.AhoraLocal.Date.AddDays(1).AddHours(8);
        return new PedidoEdicionDto(null, folio, nombre is null ? null : clienteId, nombre, lista, entrega, null, []);
    }

    /// <summary>Pantalla 07b: un pedido pendiente para editarlo.</summary>
    public async Task<Resultado<PedidoEdicionDto>> ParaEditarAsync(int pedidoId, CancellationToken cancelacion = default)
    {
        var pedido = await pedidos.ObtenerAsync(pedidoId, cancelacion);
        if (pedido is null)
        {
            return Resultado.Falla<PedidoEdicionDto>("pedido.no-existe", "No encontré ese pedido.");
        }

        if (pedido.Estado != EstadoPedido.Pendiente)
        {
            return Resultado.Falla<PedidoEdicionDto>("pedido.no-pendiente", $"El pedido {pedido.Folio} ya no está pendiente.");
        }

        var (nombre, lista) = await DescribirClienteAsync(pedido.ClienteId, cancelacion);
        var renglones = pedido.Renglones
            .Select(r => new RenglonPedidoDto(r.Id, r.ProductoId, r.NombreProducto, r.Cantidad, r.PrecioFijado, r.Importe))
            .ToList();
        return Resultado.Exito(new PedidoEdicionDto(
            pedido.Id, pedido.Folio, pedido.ClienteId, nombre, lista, reloj.ALocal(pedido.EntregaUtc), pedido.Nota, renglones));
    }

    /// <summary>
    /// Un renglón nuevo para el editor: valida la cantidad (RN-12) y pone el precio de hoy para el
    /// cliente (RN-01). No se guarda hasta "Guardar pedido".
    /// </summary>
    public async Task<Resultado<RenglonPedidoDto>> RenglonNuevoAsync(int clienteId, int productoId, decimal cantidad, CancellationToken cancelacion = default)
    {
        var producto = await catalogo.ProductoAsync(productoId, cancelacion);
        if (producto is not { Activo: true })
        {
            return Resultado.Falla<RenglonPedidoDto>("pedido.producto-inactivo", "Ese producto no está activo. Actívalo en Catálogo para pedirlo.");
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is not { Activo: true })
        {
            return Resultado.Falla<RenglonPedidoDto>("pedido.sin-cliente", "Elige primero al cliente del pedido.");
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var valida = Cantidad.Crear(cantidad, producto.Unidad, config.MaximoKgPorRenglon);
        if (valida.EsFalla)
        {
            return Resultado<RenglonPedidoDto>.DesdeFalla(valida);
        }

        var precio = await PrecioAsync(cliente, producto, cancelacion);
        return Resultado.Exito(new RenglonPedidoDto(null, producto.Id, producto.Nombre, valida.Valor, precio, CalculadoraVenta.Importe(valida.Valor, precio)));
    }

    /// <summary>Corregir la cantidad de un renglón en el editor: el precio no cambia (P-01, RN-19).</summary>
    public async Task<Resultado<RenglonPedidoDto>> CambiarCantidadAsync(RenglonPedidoDto renglon, decimal cantidad, CancellationToken cancelacion = default)
    {
        var config = await configuracion.ObtenerAsync(cancelacion);
        var valida = Cantidad.Crear(cantidad, renglon.Cantidad.Unidad, config.MaximoKgPorRenglon);
        return valida.EsFalla
            ? Resultado<RenglonPedidoDto>.DesdeFalla(valida)
            : Resultado.Exito(renglon with { Cantidad = valida.Valor, Importe = CalculadoraVenta.Importe(valida.Valor, renglon.Precio) });
    }

    /// <summary>"Repetir último pedido": los productos y cantidades del último pedido del cliente, con los precios de hoy.</summary>
    public async Task<Resultado<IReadOnlyList<RenglonPedidoDto>>> RepetirUltimoAsync(int clienteId, CancellationToken cancelacion = default)
    {
        var ultimo = await pedidos.UltimoDelClienteAsync(clienteId, cancelacion);
        if (ultimo is null)
        {
            return Resultado.Falla<IReadOnlyList<RenglonPedidoDto>>("pedido.sin-anterior", "Este cliente todavía no tiene pedidos anteriores.");
        }

        var renglones = new List<RenglonPedidoDto>();
        var omitidos = new List<string>();
        foreach (var r in ultimo.Renglones)
        {
            var nuevo = await RenglonNuevoAsync(clienteId, r.ProductoId, r.Cantidad.Valor, cancelacion);
            if (nuevo.EsExito)
            {
                renglones.Add(nuevo.Valor);
            }
            else
            {
                omitidos.Add(r.NombreProducto);
            }
        }

        return renglones.Count == 0
            ? Resultado.Falla<IReadOnlyList<RenglonPedidoDto>>("pedido.sin-productos", $"Los productos del pedido {ultimo.Folio} ya no están activos.")
            : Resultado.Exito<IReadOnlyList<RenglonPedidoDto>>(renglones);
    }

    /// <summary>Totales del borrador para la pantalla (RN-02, RN-03; RN-13: kilos y piezas son estadística).</summary>
    public static ResumenPedidoDto Resumir(IEnumerable<RenglonPedidoDto> renglones)
    {
        var lista = renglones.ToList();
        return new ResumenPedidoDto(
            lista.Count,
            lista.Where(r => r.Cantidad.Unidad == UnidadVenta.Kilo).Sum(r => r.Cantidad.Valor),
            (int)lista.Where(r => r.Cantidad.Unidad == UnidadVenta.Pieza).Sum(r => r.Cantidad.Valor),
            CalculadoraVenta.Subtotal(lista.Select(r => r.Importe)));
    }

    /// <summary>
    /// Guarda el alta (RF-30, con folio P-0000 en la misma transacción, RN-07) o la edición (RF-31).
    /// Los precios se ponen aquí: los renglones que ya existían conservan el suyo y los nuevos toman el
    /// de hoy (RN-19, P-01).
    /// </summary>
    public async Task<Resultado<Folio>> GuardarAsync(PedidoBorrador borrador, CancellationToken cancelacion = default)
    {
        if (sesion.UsuarioId is not { } usuarioId)
        {
            return Resultado.Falla<Folio>("sesion.sin-iniciar", "Tu sesión terminó. Vuelve a entrar con tu PIN.");
        }

        var cliente = await clientes.ObtenerAsync(borrador.ClienteId, cancelacion);
        if (cliente is not { Activo: true })
        {
            // RN-20: un cliente dado de baja no aparece en Pedidos.
            return Resultado.Falla<Folio>("pedido.sin-cliente", "Elige un cliente registrado y activo para el pedido.");
        }

        if (borrador.Renglones.Count == 0)
        {
            return Resultado.Falla<Folio>("pedido.sin-renglones", "Agrega al menos un producto al pedido.");
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var entregaUtc = reloj.AUtc(borrador.EntregaLocal);
        Pedido pedido;
        var esNuevo = borrador.Id is null;
        if (borrador.Id is { } id)
        {
            var existente = await pedidos.ObtenerAsync(id, cancelacion);
            if (existente is null)
            {
                return Resultado.Falla<Folio>("pedido.no-existe", "No encontré ese pedido.");
            }

            pedido = existente;
            if (pedido.ClienteId != cliente.Id)
            {
                // D-69: el cliente de un pedido no se cambia una vez que tiene productos (como D-36).
                return Resultado.Falla<Folio>("pedido.cambio-cliente", "El cliente de un pedido no se cambia. Cancélalo y haz uno nuevo para el otro cliente.");
            }

            var entrega = pedido.CambiarEntrega(entregaUtc, borrador.Nota);
            if (entrega.EsFalla)
            {
                return Resultado<Folio>.DesdeFalla(entrega);
            }

            // Renglones que se quitaron.
            var conservados = borrador.Renglones.Where(r => r.Id is not null).Select(r => r.Id!.Value).ToHashSet();
            foreach (var quitado in pedido.Renglones.Where(r => !conservados.Contains(r.Id)).ToList())
            {
                pedido.QuitarRenglon(quitado);
            }

            // Cantidades de los que siguen: mismo precio (P-01).
            foreach (var r in borrador.Renglones.Where(r => r.Id is not null))
            {
                var renglon = pedido.Renglones.SingleOrDefault(x => x.Id == r.Id);
                if (renglon is null)
                {
                    return Resultado.Falla<Folio>("pedido.renglon", "Un renglón del pedido ya no existe. Vuelve a abrir el pedido.");
                }

                var cantidad = Cantidad.Crear(r.Cantidad, renglon.Cantidad.Unidad, config.MaximoKgPorRenglon);
                if (cantidad.EsFalla)
                {
                    return Resultado<Folio>.DesdeFalla(cantidad);
                }

                pedido.CambiarCantidad(renglon, cantidad.Valor);
            }
        }
        else
        {
            var folio = await folios.SiguienteAsync(SerieFolio.Pedido, cancelacion);
            pedido = Pedido.Crear(folio, cliente.Id, entregaUtc, borrador.Nota, usuarioId, reloj.AhoraUtc);
            pedidos.Agregar(pedido);
        }

        // Renglones nuevos: precio de hoy para este cliente (RN-01, P-01).
        foreach (var r in borrador.Renglones.Where(r => r.Id is null))
        {
            var producto = await catalogo.ProductoAsync(r.ProductoId, cancelacion);
            if (producto is not { Activo: true })
            {
                return Resultado.Falla<Folio>("pedido.producto-inactivo", "Un producto del pedido ya no está activo. Quítalo o actívalo en Catálogo.");
            }

            var cantidad = Cantidad.Crear(r.Cantidad, producto.Unidad, config.MaximoKgPorRenglon);
            if (cantidad.EsFalla)
            {
                return Resultado<Folio>.DesdeFalla(cantidad);
            }

            var agregado = pedido.AgregarRenglon(producto.Id, producto.Nombre, cantidad.Valor, await PrecioAsync(cliente, producto, cancelacion));
            if (agregado.EsFalla)
            {
                return Resultado<Folio>.DesdeFalla(agregado);
            }
        }

        bitacora.Registrar(
            esNuevo ? AccionBitacora.PedidoCreado : AccionBitacora.PedidoEditado,
            $"{pedido.Folio}, {cliente.Nombre}, {pedido.Total}, entrega {reloj.ALocal(pedido.EntregaUtc).ToString("dd/MM/yyyy HH:mm", Invariante)}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(pedido.Folio);
    }

    /// <summary>Pantalla 07c y "Ver pedido" al surtir.</summary>
    public async Task<Resultado<PedidoResumenDto>> ResumenAsync(int pedidoId, CancellationToken cancelacion = default)
    {
        var pedido = await pedidos.ObtenerAsync(pedidoId, cancelacion);
        if (pedido is null)
        {
            return Resultado.Falla<PedidoResumenDto>("pedido.no-existe", "No encontré ese pedido.");
        }

        var cliente = await clientes.ObtenerAsync(pedido.ClienteId, cancelacion);
        return Resultado.Exito(new PedidoResumenDto(
            pedido.Id, pedido.Folio, cliente?.Nombre ?? string.Empty, reloj.ALocal(pedido.EntregaUtc), Detalle(pedido), pedido.Total, pedido.Nota));
    }

    /// <summary>RF-31: el pedido pasa a Cancelado con motivo; el folio no se vuelve a usar (RN-07).</summary>
    public async Task<Resultado> CancelarAsync(int pedidoId, string motivo, CancellationToken cancelacion = default)
    {
        var pedido = await pedidos.ObtenerAsync(pedidoId, cancelacion);
        if (pedido is null)
        {
            return Resultado.Falla("pedido.no-existe", "No encontré ese pedido.");
        }

        var cancelado = pedido.Cancelar(motivo);
        if (cancelado.EsFalla)
        {
            return cancelado;
        }

        var cliente = await clientes.ObtenerAsync(pedido.ClienteId, cancelacion);
        bitacora.Registrar(AccionBitacora.PedidoCancelado, $"{pedido.Folio}, {cliente?.Nombre}, {pedido.Total}. Motivo: {pedido.MotivoCancelacion}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>"Bistec 5 kg, Molida 3 kg, Salchicha 2 pza".</summary>
    internal static string Detalle(Pedido pedido) =>
        string.Join(", ", pedido.Renglones.Select(r => $"{r.NombreProducto} {TextoCantidad(r.Cantidad)}"));

    private static string TextoCantidad(Cantidad cantidad) => cantidad.Unidad == UnidadVenta.Kilo
        ? $"{cantidad.Valor.ToString("0.###", Invariante)} kg"
        : $"{cantidad.Valor.ToString("0", Invariante)} pza";

    private async Task<(string? Nombre, string? Lista)> DescribirClienteAsync(int clienteId, CancellationToken cancelacion)
    {
        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is not { Activo: true })
        {
            return (null, null);
        }

        var tipo = await catalogo.TipoClienteAsync(cliente.TipoClienteId, cancelacion);
        var especiales = await clientes.PreciosEspecialesDeAsync(cliente.Id, cancelacion);
        var lista = $"Lista de precios: {tipo?.Nombre}";
        if (especiales.Count > 0)
        {
            var productos = (await catalogo.ProductosAsync(cancelacion)).ToDictionary(p => p.Id, p => p.Nombre);
            lista += " · precio especial en " + string.Join(", ", especiales.Select(e => productos.GetValueOrDefault(e.ProductoId)).Where(n => n is not null));
        }

        return (cliente.Nombre, lista);
    }

    // RN-01: precio especial del cliente → lista o porcentaje de su tipo → precio normal.
    private async Task<Dinero> PrecioAsync(Cliente cliente, Producto producto, CancellationToken cancelacion)
    {
        var tipo = await catalogo.TipoClienteAsync(cliente.TipoClienteId, cancelacion);
        var deLista = tipo is null
            ? null
            : (await catalogo.PreciosListaAsync(cancelacion)).SingleOrDefault(l => l.TipoClienteId == tipo.Id && l.ProductoId == producto.Id)?.Precio;
        var especial = await clientes.PrecioEspecialAsync(cliente.Id, producto.Id, cancelacion);
        return CalculadoraPrecio.PrecioPorUnidad(producto.PrecioNormal, tipo, deLista, especial);
    }
}
