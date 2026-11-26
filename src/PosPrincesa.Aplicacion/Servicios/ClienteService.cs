using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Clientes (RF-12 a RF-14): alta y edición para todos; límite, plazo, precios especiales, baja y
/// reactivación solo para el Dueño (RN-22, sección 7). Todo cambio queda en la bitácora (sección 8).
/// </summary>
public sealed class ClienteService(
    IRepositorioClientes clientes,
    IRepositorioCuentas cuentas,
    IRepositorioCatalogo catalogo,
    IRepositorioUsuarios usuarios,
    IRepositorioConfiguracion configuracion,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    private const string SoloDuenoCredito = "Solo el dueño cambia el límite de crédito, el plazo y los precios especiales.";
    private const string SoloDuenoBaja = "Solo el dueño da de baja o reactiva clientes.";

    public async Task<ClientesDto> ListaAsync(CancellationToken cancelacion = default)
    {
        var todos = await clientes.ListarTodosAsync(cancelacion);
        var tipos = await NombresTipoAsync(cancelacion);
        var saldos = await cuentas.SaldosPorClienteAsync(cancelacion);
        var activos = todos
            .Where(c => c.Activo)
            .Select(c => new ClienteFilaDto(c.Id, c.Nombre, tipos.GetValueOrDefault(c.TipoClienteId, string.Empty), saldos.GetValueOrDefault(c.Id, Dinero.Cero)))
            .ToList();
        return new ClientesDto(activos, todos.Count(c => !c.Activo), PuedeCredito(), PuedeBaja());
    }

    public async Task<Resultado<ClienteDetalleDto>> DetalleAsync(int clienteId, CancellationToken cancelacion = default)
    {
        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla<ClienteDetalleDto>("cliente.no-existe", "No encontré ese cliente.");
        }

        var tipo = await catalogo.TipoClienteAsync(cliente.TipoClienteId, cancelacion);
        var config = await configuracion.ObtenerAsync(cancelacion);
        var susCuentas = await cuentas.DelClienteAsync(clienteId, cancelacion);
        var saldo = Dinero.Suma(susCuentas.Select(c => c.Saldo));
        var movimientos = MovimientosCliente.Armar(susCuentas, await cuentas.AbonosDelClienteAsync(clienteId, cancelacion), reloj);

        return Resultado.Exito(new ClienteDetalleDto(
            cliente.Id,
            cliente.Nombre,
            cliente.TipoClienteId,
            tipo?.Nombre ?? string.Empty,
            DescribirLista(tipo),
            cliente.Telefono,
            cliente.Nota,
            cliente.Activo,
            saldo,
            cliente.SaldoAFavor,
            cliente.LimiteCredito,
            cliente.LimiteCredito - saldo,
            cliente.PlazoDias,
            MovimientosCliente.TicketsConSaldo(susCuentas, config.UmbralPorVencerDias, reloj),
            await PreciosEspecialesAsync(cliente, tipo, cancelacion),
            movimientos.AsEnumerable().Reverse().Take(10).ToList()));
    }

    public async Task<IReadOnlyList<TipoClienteOpcionDto>> TiposClienteAsync(CancellationToken cancelacion = default) =>
        (await catalogo.TiposClienteAsync(cancelacion)).Select(t => new TipoClienteOpcionDto(t.Id, t.Nombre, DescribirLista(t))).ToList();

    /// <summary>Alta (05c) o edición (05b). El Cajero no cambia límite ni plazo (RN-22).</summary>
    public async Task<Resultado<int>> GuardarAsync(ClienteEdicion datos, CancellationToken cancelacion = default)
    {
        if (await catalogo.TipoClienteAsync(datos.TipoClienteId, cancelacion) is null)
        {
            return Resultado.Falla<int>("cliente.sin-tipo", "Elige el tipo de cliente.");
        }

        Cliente cliente;
        if (datos.Id is { } id)
        {
            var existente = await clientes.ObtenerAsync(id, cancelacion);
            if (existente is null)
            {
                return Resultado.Falla<int>("cliente.no-existe", "No encontré ese cliente.");
            }

            cliente = existente;
            var antes = (cliente.Nombre, cliente.TipoClienteId, cliente.Telefono, cliente.Nota);
            var editado = cliente.Editar(datos.Nombre, datos.TipoClienteId, datos.Telefono, datos.Nota);
            if (editado.EsFalla)
            {
                return Resultado<int>.DesdeFalla(editado);
            }

            if (antes != (cliente.Nombre, cliente.TipoClienteId, cliente.Telefono, cliente.Nota))
            {
                bitacora.Registrar(AccionBitacora.ClienteEdicion, cliente.Nombre);
            }
        }
        else
        {
            var nuevo = Cliente.Crear(datos.Nombre, datos.TipoClienteId, datos.Telefono, datos.Nota);
            if (nuevo.EsFalla)
            {
                return Resultado<int>.DesdeFalla(nuevo);
            }

            cliente = nuevo.Valor;
            clientes.Agregar(cliente);
            bitacora.Registrar(AccionBitacora.ClienteAlta, cliente.Nombre);
        }

        // RN-22: solo el Dueño cambia el límite y el plazo; si el Cajero los manda distintos, se rechaza.
        if (datos.LimiteCredito != cliente.LimiteCredito || datos.PlazoDias != cliente.PlazoDias)
        {
            if (!PuedeCredito())
            {
                return Resultado.Falla<int>("permiso.denegado", SoloDuenoCredito);
            }

            var antes = $"{cliente.LimiteCredito}, {cliente.PlazoDias} días";
            var credito = cliente.CambiarCredito(datos.LimiteCredito, datos.PlazoDias);
            if (credito.EsFalla)
            {
                return Resultado<int>.DesdeFalla(credito);
            }

            bitacora.Registrar(AccionBitacora.CambioCredito, $"{cliente.Nombre}: de {antes} a {cliente.LimiteCredito}, {cliente.PlazoDias} días");
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(cliente.Id);
    }

    /// <summary>Pantalla 05d: lo que revisa RN-20 antes de dar de baja.</summary>
    public async Task<Resultado<RevisionBajaDto>> RevisarBajaAsync(int clienteId, CancellationToken cancelacion = default)
    {
        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla<RevisionBajaDto>("cliente.no-existe", "No encontré ese cliente.");
        }

        var saldo = Dinero.Suma((await cuentas.DelClienteAsync(clienteId, cancelacion)).Select(c => c.Saldo));
        var pedidos = await clientes.PedidosPendientesAsync(clienteId, cancelacion);
        var evaluacion = PoliticaBajaCliente.Evaluar(cliente, saldo, pedidos);
        return Resultado.Exito(new RevisionBajaDto(
            cliente.Nombre, saldo, cliente.SaldoAFavor, pedidos, evaluacion.EsExito, evaluacion.EsFalla ? evaluacion.MensajeError : null));
    }

    /// <summary>RF-13, RN-20: solo el Dueño; conserva el historial.</summary>
    public async Task<Resultado> DarDeBajaAsync(int clienteId, string? motivo, CancellationToken cancelacion = default)
    {
        if (!PuedeBaja() || sesion.UsuarioId is not { } usuarioId)
        {
            return Resultado.Falla("permiso.denegado", SoloDuenoBaja);
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla("cliente.no-existe", "No encontré ese cliente.");
        }

        var saldo = Dinero.Suma((await cuentas.DelClienteAsync(clienteId, cancelacion)).Select(c => c.Saldo));
        var baja = cliente.DarDeBaja(saldo, await clientes.PedidosPendientesAsync(clienteId, cancelacion), usuarioId, motivo, reloj.AhoraUtc);
        if (baja.EsFalla)
        {
            return baja;
        }

        bitacora.Registrar(AccionBitacora.ClienteBaja, cliente.MotivoBaja is null ? cliente.Nombre : $"{cliente.Nombre}. Motivo: {cliente.MotivoBaja}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public async Task<IReadOnlyList<ClienteBajaDto>> DadosDeBajaAsync(CancellationToken cancelacion = default)
    {
        var tipos = await NombresTipoAsync(cancelacion);
        var nombres = (await usuarios.ListarActivosAsync(cancelacion)).ToDictionary(u => u.Id, u => u.Nombre);
        var lista = new List<ClienteBajaDto>();
        foreach (var c in (await clientes.ListarTodosAsync(cancelacion)).Where(c => !c.Activo))
        {
            var porQuien = c.BajaPorUsuarioId is { } u
                ? nombres.GetValueOrDefault(u) ?? (await usuarios.ObtenerAsync(u, cancelacion))?.Nombre
                : null;
            lista.Add(new ClienteBajaDto(
                c.Id, c.Nombre, c.Telefono, tipos.GetValueOrDefault(c.TipoClienteId, string.Empty),
                c.FechaBajaUtc is { } f ? reloj.ALocal(f) : null, porQuien, c.MotivoBaja));
        }

        return lista;
    }

    public async Task<Resultado> ReactivarAsync(int clienteId, CancellationToken cancelacion = default)
    {
        if (!PuedeBaja())
        {
            return Resultado.Falla("permiso.denegado", SoloDuenoBaja);
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla("cliente.no-existe", "No encontré ese cliente.");
        }

        cliente.Reactivar();
        bitacora.Registrar(AccionBitacora.ClienteReactivacion, cliente.Nombre);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    // ============ Precios especiales (RF-14, RN-01, RN-22) ============

    /// <summary>Pantalla 05g: productos activos con su precio normal, el de la lista del cliente y el especial que ya tenga.</summary>
    public async Task<Resultado<IReadOnlyList<ProductoPrecioEspecialDto>>> ProductosParaPrecioEspecialAsync(int clienteId, CancellationToken cancelacion = default)
    {
        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla<IReadOnlyList<ProductoPrecioEspecialDto>>("cliente.no-existe", "No encontré ese cliente.");
        }

        var tipo = await catalogo.TipoClienteAsync(cliente.TipoClienteId, cancelacion);
        var listas = await ListasDelTipoAsync(tipo, cancelacion);
        var especiales = await clientes.PreciosEspecialesAsync(clienteId, cancelacion);
        IReadOnlyList<ProductoPrecioEspecialDto> productos = (await catalogo.ProductosAsync(cancelacion))
            .Where(p => p.Activo)
            .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new ProductoPrecioEspecialDto(
                p.Id, p.Nombre, p.Unidad, p.PrecioNormal,
                CalculadoraPrecio.PrecioPorUnidad(p.PrecioNormal, tipo, listas.TryGetValue(p.Id, out var l) ? l : null, null),
                especiales.TryGetValue(p.Id, out var e) ? e : null))
            .ToList();
        return Resultado.Exito(productos);
    }

    /// <summary>Diferencia del precio especial contra el de su lista ("$10.00 menos, −4.8 %").</summary>
    public static ComparacionPrecioDto Comparar(Dinero precioLista, Dinero precioEspecial)
    {
        var diferencia = precioLista - precioEspecial;
        var porcentaje = precioLista.EsCero
            ? 0m
            : Math.Round((precioEspecial.Valor - precioLista.Valor) / precioLista.Valor * 100m, 1, MidpointRounding.AwayFromZero);
        return new ComparacionPrecioDto(diferencia, porcentaje);
    }

    public async Task<Resultado> GuardarPrecioEspecialAsync(int clienteId, int productoId, Dinero precio, CancellationToken cancelacion = default)
    {
        if (!PuedeCredito())
        {
            return Resultado.Falla("permiso.denegado", SoloDuenoCredito);
        }

        if (!precio.EsPositivo)
        {
            return Resultado.Falla("precio-especial.no-positivo", "El precio especial debe ser mayor que $0.00.");
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        var producto = await catalogo.ProductoAsync(productoId, cancelacion);
        if (cliente is null || producto is null)
        {
            return Resultado.Falla("precio-especial.no-existe", "Elige el cliente y el producto.");
        }

        var existente = await clientes.ObtenerPrecioEspecialAsync(clienteId, productoId, cancelacion);
        string detalle;
        if (existente is null)
        {
            clientes.AgregarPrecioEspecial(new PrecioEspecial(clienteId, productoId, precio));
            detalle = $"{cliente.Nombre}: {producto.Nombre} a {precio}";
        }
        else
        {
            detalle = $"{cliente.Nombre}: {producto.Nombre} de {existente.Precio} a {precio}";
            existente.CambiarPrecio(precio);
        }

        bitacora.Registrar(AccionBitacora.PrecioEspecial, detalle);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public async Task<Resultado> QuitarPrecioEspecialAsync(int clienteId, int productoId, CancellationToken cancelacion = default)
    {
        if (!PuedeCredito())
        {
            return Resultado.Falla("permiso.denegado", SoloDuenoCredito);
        }

        var existente = await clientes.ObtenerPrecioEspecialAsync(clienteId, productoId, cancelacion);
        if (existente is null)
        {
            return Resultado.Exito();
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        var producto = await catalogo.ProductoAsync(productoId, cancelacion);
        clientes.QuitarPrecioEspecial(existente);
        bitacora.Registrar(AccionBitacora.PrecioEspecial, $"{cliente?.Nombre}: se quitó el precio especial de {producto?.Nombre} ({existente.Precio})");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    // ============ Apoyo ============

    internal static string DescribirLista(TipoCliente? tipo) => tipo switch
    {
        null => string.Empty,
        { ModoPrecio: ModoPrecio.Porcentaje } => $"{tipo.Porcentaje} menos que el precio normal",
        _ => $"Lista {tipo.Nombre}",
    };

    private bool PuedeCredito() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.CambiarCreditoYPreciosEspeciales) == Acceso.Permitido;

    private bool PuedeBaja() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.DarDeBajaOReactivarCliente) == Acceso.Permitido;

    private async Task<Dictionary<int, string>> NombresTipoAsync(CancellationToken cancelacion) =>
        (await catalogo.TiposClienteAsync(cancelacion)).ToDictionary(t => t.Id, t => t.Nombre);

    private async Task<Dictionary<int, Dinero>> ListasDelTipoAsync(TipoCliente? tipo, CancellationToken cancelacion) =>
        tipo is null
            ? []
            : (await catalogo.PreciosListaAsync(cancelacion)).Where(l => l.TipoClienteId == tipo.Id).ToDictionary(l => l.ProductoId, l => l.Precio);

    private async Task<IReadOnlyList<PrecioEspecialDto>> PreciosEspecialesAsync(Cliente cliente, TipoCliente? tipo, CancellationToken cancelacion)
    {
        var especiales = await clientes.PreciosEspecialesDeAsync(cliente.Id, cancelacion);
        if (especiales.Count == 0)
        {
            return [];
        }

        var productos = (await catalogo.ProductosAsync(cancelacion)).ToDictionary(p => p.Id);
        var listas = await ListasDelTipoAsync(tipo, cancelacion);
        return especiales
            .Where(e => productos.ContainsKey(e.ProductoId))
            .Select(e =>
            {
                var p = productos[e.ProductoId];
                var lista = CalculadoraPrecio.PrecioPorUnidad(p.PrecioNormal, tipo, listas.TryGetValue(p.Id, out var l) ? l : null, null);
                return new PrecioEspecialDto(p.Id, p.Nombre, p.Unidad, e.Precio, lista);
            })
            .OrderBy(e => e.Producto, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}

/// <summary>Arma los movimientos de un cliente (cargos y abonos) con su saldo corrido.</summary>
internal static class MovimientosCliente
{
    /// <summary>Del más antiguo al más reciente. El saldo es lo que debe menos su saldo a favor (D-11).</summary>
    public static List<MovimientoClienteDto> Armar(IReadOnlyList<CuentaPorCobrar> cuentas, IReadOnlyList<Abono> abonos, IReloj reloj)
    {
        var eventos = cuentas
            .Select(c => (Fecha: c.FechaVentaUtc, Concepto: "Venta a crédito", Folio: c.FolioVenta.ToString(), Cargo: (Dinero?)c.MontoOriginal, Abono: (Dinero?)null))
            .Concat(abonos.Select(a => (
                Fecha: a.FechaUtc,
                Concepto: ConceptoAbono(a),
                Folio: a.Folio.ToString(),
                Cargo: (Dinero?)null,
                Abono: (Dinero?)a.Monto)))
            .OrderBy(e => e.Fecha)
            .ToList();

        var saldo = Dinero.Cero;
        var movimientos = new List<MovimientoClienteDto>(eventos.Count);
        foreach (var e in eventos)
        {
            saldo = saldo + (e.Cargo ?? Dinero.Cero) - (e.Abono ?? Dinero.Cero);
            movimientos.Add(new MovimientoClienteDto(reloj.ALocal(e.Fecha), e.Concepto, e.Folio, e.Cargo, e.Abono, saldo));
        }

        return movimientos;
    }

    private static string ConceptoAbono(Abono abono)
    {
        var forma = abono.FormaPago switch
        {
            FormaPago.Efectivo => "en efectivo",
            FormaPago.Tarjeta => "con tarjeta",
            _ => "por transferencia",
        };
        var tickets = abono.Aplicaciones.Select(a => a.Cuenta.FolioVenta.ToString()).ToList();
        return tickets.Count == 0 ? $"Abono {forma}" : $"Abono {forma} ({string.Join(", ", tickets)})";
    }

    /// <summary>Tickets con saldo, del más antiguo al más reciente, clasificados con RN-09.</summary>
    public static IReadOnlyList<TicketSaldoDto> TicketsConSaldo(IEnumerable<CuentaPorCobrar> cuentas, int umbralDias, IReloj reloj) =>
        cuentas
            .Where(c => c.Saldo.EsPositivo)
            .OrderBy(c => c.FechaVentaUtc)
            .ThenBy(c => c.FolioVenta.Numero)
            .Select(c =>
            {
                var hoy = reloj.HoyLocal;
                var estado = c.Clasificar(hoy, umbralDias);
                var atraso = estado == EstadoCuenta.Vencida ? hoy.DayNumber - c.Vencimiento.DayNumber : 0;
                var fecha = DateOnly.FromDateTime(reloj.ALocal(c.FechaVentaUtc));
                return new TicketSaldoDto(c.FolioVenta, fecha, c.Vencimiento, c.Saldo, estado, atraso);
            })
            .ToList();
}
