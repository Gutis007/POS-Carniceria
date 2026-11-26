using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>Cuentas por cobrar (RF-34 a RF-38): abonos (RN-18) y estado de cuenta.</summary>
public sealed class CuentasService(
    IRepositorioClientes clientes,
    IRepositorioCuentas cuentas,
    IRepositorioCatalogo catalogo,
    IRepositorioTurnos turnos,
    IRepositorioConfiguracion configuracion,
    IGeneradorFolios folios,
    IExportador exportador,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    /// <summary>Montos rápidos de la pantalla 06 junto a "Pagar todo" (como el prototipo).</summary>
    public static readonly IReadOnlyList<Dinero> MontosAbono = [Dinero.Pesos(1000m), Dinero.Pesos(500m)];

    /// <summary>Inicio (RF-49): cada ticket con saldo, del que vence primero al último (RN-09).</summary>
    public async Task<IReadOnlyList<CuentaInicioDto>> PorCobrarAsync(CancellationToken cancelacion = default)
    {
        var config = await configuracion.ObtenerAsync(cancelacion);
        var nombres = (await clientes.ListarTodosAsync(cancelacion)).ToDictionary(c => c.Id, c => c.Nombre);
        return (await cuentas.ConSaldoAsync(cancelacion))
            .GroupBy(c => c.ClienteId)
            .SelectMany(g => MovimientosCliente.TicketsConSaldo(g, config.UmbralPorVencerDias, reloj)
                .Select(t => new CuentaInicioDto(g.Key, nombres.GetValueOrDefault(g.Key, string.Empty), t)))
            .OrderBy(c => c.Ticket.Vencimiento)
            .ThenBy(c => c.Ticket.Folio.Numero)
            .ToList();
    }

    /// <summary>Pantalla 06: cómo se repartiría el abono (RN-18), sin registrarlo todavía.</summary>
    public async Task<Resultado<VistaAbonoDto>> VistaAbonoAsync(int clienteId, Dinero monto, CancellationToken cancelacion = default)
    {
        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla<VistaAbonoDto>("cliente.no-existe", "No encontré ese cliente.");
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var susCuentas = await cuentas.DelClienteAsync(clienteId, cancelacion);
        var saldo = Dinero.Suma(susCuentas.Select(c => c.Saldo));
        var pendientes = susCuentas.Where(c => c.Saldo.EsPositivo).OrderBy(c => c.FechaVentaUtc).ThenBy(c => c.FolioVenta.Numero).ToList();

        var aplicado = new Dictionary<CuentaPorCobrar, Dinero>();
        var aFavor = Dinero.Cero;
        if (monto.EsPositivo)
        {
            var reparto = AplicadorAbonos.Repartir(monto, pendientes).Valor;
            foreach (var (cuenta, parte) in reparto.Aplicaciones)
            {
                aplicado[cuenta] = parte;
            }

            aFavor = reparto.SaldoAFavor;
        }

        var hoy = reloj.HoyLocal;
        var filas = pendientes.Select(c =>
        {
            var parte = aplicado.GetValueOrDefault(c, Dinero.Cero);
            return new RepartoTicketDto(c.FolioVenta, c.Vencimiento, c.Clasificar(hoy, config.UmbralPorVencerDias), c.Saldo, parte, c.Saldo - parte);
        }).ToList();

        var abonado = monto.EsPositivo ? monto - aFavor : Dinero.Cero;
        var tipo = await catalogo.TipoClienteAsync(cliente.TipoClienteId, cancelacion);
        return Resultado.Exito(new VistaAbonoDto(
            cliente.Id, cliente.Nombre, tipo?.Nombre, cliente.PlazoDias, saldo, monto.EsPositivo ? monto : Dinero.Cero, saldo - abonado, aFavor, filas));
    }

    /// <summary>
    /// RF-35, RN-18: registra el abono de quien tiene la sesión, dentro de su turno abierto (D-57), para
    /// que el efectivo cuente en su corte (RN-10). Queda en la bitácora (pantalla 06).
    /// </summary>
    public async Task<Resultado<AbonoRegistradoDto>> RegistrarAbonoAsync(int clienteId, Dinero monto, FormaPago forma, CancellationToken cancelacion = default)
    {
        if (sesion.UsuarioId is not { } usuarioId)
        {
            return Resultado.Falla<AbonoRegistradoDto>("sesion.sin-iniciar", "Tu sesión terminó. Vuelve a entrar con tu PIN.");
        }

        var turno = await turnos.ObtenerAbiertoAsync(usuarioId, cancelacion);
        if (turno is null)
        {
            return Resultado.Falla<AbonoRegistradoDto>("caja.sin-turno", "No tienes un turno abierto. Abre la caja para registrar abonos.");
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla<AbonoRegistradoDto>("cliente.no-existe", "No encontré ese cliente.");
        }

        var susCuentas = await cuentas.DelClienteAsync(clienteId, cancelacion);

        // D-61, RN-07: el folio A-0000 se reserva en la misma transacción que el abono.
        var folio = await folios.SiguienteAsync(SerieFolio.Abono, cancelacion);
        var abono = Abono.Registrar(cliente, monto, forma, usuarioId, turno.Id, reloj.AhoraUtc, susCuentas, folio);
        if (abono.EsFalla)
        {
            return Resultado<AbonoRegistradoDto>.DesdeFalla(abono);
        }

        cuentas.AgregarAbono(abono.Valor);
        var tickets = abono.Valor.Aplicaciones.Select(a => $"{a.Cuenta.FolioVenta} ({a.Monto})").ToList();
        var detalle = $"{folio}, {cliente.Nombre}: {monto} {VentaService.Texto(forma)}" + (tickets.Count > 0 ? $" a {string.Join(", ", tickets)}" : string.Empty);
        if (abono.Valor.SaldoAFavorGenerado.EsPositivo)
        {
            detalle += $"; {abono.Valor.SaldoAFavorGenerado} a su favor";
        }

        bitacora.Registrar(AccionBitacora.Abono, detalle);
        await unidadDeTrabajo.GuardarAsync(cancelacion);

        return Resultado.Exito(new AbonoRegistradoDto(
            folio,
            monto,
            Dinero.Suma(susCuentas.Select(c => c.Saldo)),
            abono.Valor.SaldoAFavorGenerado,
            abono.Valor.Aplicaciones.Select(a => a.Cuenta.FolioVenta.ToString()).ToList()));
    }

    /// <summary>D-63: el estado de cuenta abre del día 1 del mes anterior a hoy (1 oct – 4 nov en el prototipo).</summary>
    public (DateOnly Desde, DateOnly Hasta) PeriodoPredeterminado()
    {
        var hoy = reloj.HoyLocal;
        var mesAnterior = hoy.AddMonths(-1);
        return (new DateOnly(mesAnterior.Year, mesAnterior.Month, 1), hoy);
    }

    /// <summary>RF-38: guarda en PDF el mismo estado de cuenta que se ve en pantalla (D-62).</summary>
    public async Task<Resultado> GuardarEstadoCuentaPdfAsync(int clienteId, DateOnly desde, DateOnly hasta, string ruta, CancellationToken cancelacion = default)
    {
        var estado = await EstadoCuentaAsync(clienteId, desde, hasta, cancelacion);
        return estado.EsFalla ? estado : await exportador.EstadoCuentaPdfAsync(estado.Valor, ruta, cancelacion);
    }

    /// <summary>RF-38: saldo anterior, cargos y abonos del periodo, movimientos y tickets pendientes.</summary>
    public async Task<Resultado<EstadoCuentaDto>> EstadoCuentaAsync(int clienteId, DateOnly desde, DateOnly hasta, CancellationToken cancelacion = default)
    {
        if (hasta < desde)
        {
            return Resultado.Falla<EstadoCuentaDto>("estado-cuenta.periodo", "La fecha final no puede ser antes de la inicial.");
        }

        var cliente = await clientes.ObtenerAsync(clienteId, cancelacion);
        if (cliente is null)
        {
            return Resultado.Falla<EstadoCuentaDto>("cliente.no-existe", "No encontré ese cliente.");
        }

        var config = await configuracion.ObtenerAsync(cancelacion);
        var tipo = await catalogo.TipoClienteAsync(cliente.TipoClienteId, cancelacion);
        var susCuentas = await cuentas.DelClienteAsync(clienteId, cancelacion);
        var todos = MovimientosCliente.Armar(susCuentas, await cuentas.AbonosDelClienteAsync(clienteId, cancelacion), reloj);

        var antes = todos.Where(m => DateOnly.FromDateTime(m.FechaLocal) < desde).ToList();
        var delPeriodo = todos.Where(m => DateOnly.FromDateTime(m.FechaLocal) >= desde && DateOnly.FromDateTime(m.FechaLocal) <= hasta).ToList();
        var saldoAnterior = antes.Count == 0 ? Dinero.Cero : antes[^1].Saldo;
        var cargos = Dinero.Suma(delPeriodo.Select(m => m.Cargo ?? Dinero.Cero));
        var abonos = Dinero.Suma(delPeriodo.Select(m => m.Abono ?? Dinero.Cero));
        var saldo = Dinero.Suma(susCuentas.Select(c => c.Saldo));

        return Resultado.Exito(new EstadoCuentaDto(
            config.NombreNegocio,
            cliente.Nombre,
            tipo is null ? string.Empty : $"{tipo.Nombre} ({ClienteService.DescribirLista(tipo).ToLowerInvariant()})",
            cliente.Telefono,
            cliente.LimiteCredito,
            cliente.PlazoDias,
            cliente.LimiteCredito - saldo,
            desde,
            hasta,
            reloj.AhoraLocal,
            sesion.Nombre ?? string.Empty,
            saldoAnterior,
            cargos,
            abonos,
            saldoAnterior + cargos - abonos,
            delPeriodo,
            MovimientosCliente.TicketsConSaldo(susCuentas, config.UmbralPorVencerDias, reloj)));
    }
}
