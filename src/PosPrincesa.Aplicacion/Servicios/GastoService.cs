using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Gastos (RF-43 a RF-47), gastos recurrentes (RF-46, P-05, D-70) y retiros u otros ingresos de
/// efectivo (RF-41, RF-42). Los retiros no son gastos (RN-14). Permisos según la sección 7.
/// </summary>
public sealed class GastoService(
    IRepositorioGastos gastos,
    IRepositorioTurnos turnos,
    IRepositorioUsuarios usuarios,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    private const string SoloDueno = "Solo el dueño registra gastos recurrentes, retiros y otros ingresos.";
    private const string SoloDuenoCategorias = "Solo el dueño cambia las categorías de gasto.";

    public async Task<GastosPantallaDto> PantallaAsync(CancellationToken cancelacion = default)
    {
        var categorias = await gastos.CategoriasActivasAsync(cancelacion);
        var nombresCategoria = categorias.ToDictionary(c => c.Id, c => c.Nombre);
        var nombres = (await usuarios.ListarActivosAsync(cancelacion)).ToDictionary(u => u.Id, u => u.Nombre);
        var (desde, hasta) = Hoy();
        var deHoy = await gastos.EntreAsync(desde, hasta, cancelacion);

        var filas = deHoy.Select(g => new GastoHoyDto(
            reloj.ALocal(g.FechaUtc),
            nombresCategoria.GetValueOrDefault(g.CategoriaGastoId) ?? (g.Nota ?? "Gasto"),
            string.Join(" · ", new[] { g.Proveedor, Texto(g.FormaPago), nombres.GetValueOrDefault(g.UsuarioId) }.Where(t => !string.IsNullOrEmpty(t))),
            g.Monto)).ToList();

        var hoy = reloj.HoyLocal;
        var recurrentes = (await gastos.RecurrentesActivosAsync(cancelacion))
            .OrderBy(r => r.ProximoPago)
            .Select(r => new RecurrenteDto(
                r.Id, r.Nombre, r.ProximoPago, CalendarioGasto.DiasParaPago(r.ProximoPago, hoy), r.Monto, r.Aproximado,
                CalendarioGasto.EnAviso(r.ProximoPago, r.AvisarDiasAntes, hoy), r.FormaPagoHabitual, r.Proveedor))
            .ToList();

        return new GastosPantallaDto(
            categorias.Select(c => new CategoriaGastoDto(c.Id, c.Nombre)).ToList(),
            filas,
            Dinero.Suma(deHoy.Select(g => g.Monto)),
            Dinero.Suma(deHoy.Where(g => g.FormaPago == FormaPago.Efectivo).Select(g => g.Monto)),
            recurrentes,
            EsDueno(),
            sesion.Nombre ?? string.Empty);
    }

    /// <summary>
    /// RF-43, RF-45, RF-47: el gasto se registra en el turno abierto en la caja (D-33), sea de quien sea,
    /// porque se paga con el dinero de ese cajón y cuenta en ese corte (RN-10, D-72). Así el Dueño que entró
    /// sin vender (D-38) también registra gastos, como en el prototipo.
    /// </summary>
    public async Task<Resultado> RegistrarAsync(GastoNuevo datos, CancellationToken cancelacion = default)
    {
        var contexto = await TurnoDeLaCajaAsync(cancelacion);
        if (contexto.EsFalla)
        {
            return contexto;
        }

        if (datos.FormaPago == FormaPago.Credito)
        {
            return Resultado.Falla("gasto.forma-pago", "Un gasto se paga en efectivo, con tarjeta o por transferencia.");
        }

        var categoria = await gastos.CategoriaAsync(datos.CategoriaId, cancelacion);
        if (categoria is not { Activa: true })
        {
            return Resultado.Falla("gasto.categoria", "Elige la categoría del gasto.");
        }

        var (usuarioId, turnoId) = contexto.Valor;
        var gasto = Gasto.Registrar(categoria.Id, datos.Monto, datos.FormaPago, usuarioId, turnoId, reloj.AhoraUtc, datos.Proveedor, datos.Comprobante, datos.Nota);
        if (gasto.EsFalla)
        {
            return gasto;
        }

        gastos.Agregar(gasto.Valor);
        bitacora.Registrar(AccionBitacora.Gasto, Detalle(categoria.Nombre, gasto.Valor));
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>D-75: todas las categorías de gasto, activas e inactivas. Solo el Dueño.</summary>
    public async Task<Resultado<IReadOnlyList<CategoriaGastoEdicion>>> CategoriasParaEditarAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<IReadOnlyList<CategoriaGastoEdicion>>("permiso.denegado", SoloDuenoCategorias);
        }

        var todas = await gastos.TodasLasCategoriasAsync(cancelacion);
        return Resultado.Exito<IReadOnlyList<CategoriaGastoEdicion>>(todas.Select(c => new CategoriaGastoEdicion(c.Id, c.Nombre, c.Activa)).ToList());
    }

    /// <summary>
    /// RF-44, D-75: agrega, cambia de nombre y activa o desactiva categorías. No se borran: los gastos
    /// guardados las usan. Nombres únicos sin importar mayúsculas (como D-41) y al menos una activa.
    /// </summary>
    public async Task<Resultado> GuardarCategoriasAsync(IReadOnlyList<CategoriaGastoEdicion> categorias, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDuenoCategorias);
        }

        if (categorias.Any(c => string.IsNullOrWhiteSpace(c.Nombre)))
        {
            return Resultado.Falla("categoria-gasto.sin-nombre", "Escribe el nombre de cada categoría o quita la que agregaste de más.");
        }

        var repetido = categorias.GroupBy(c => c.Nombre.Trim(), StringComparer.CurrentCultureIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (repetido is not null)
        {
            return Resultado.Falla("categoria-gasto.repetida", $"La categoría \"{repetido.Key}\" está dos veces. Cambia uno de los nombres.");
        }

        if (!categorias.Any(c => c.Activa))
        {
            return Resultado.Falla("categoria-gasto.ninguna-activa", "Deja al menos una categoría activa para poder registrar gastos.");
        }

        var existentes = (await gastos.TodasLasCategoriasAsync(cancelacion)).ToDictionary(c => c.Id);
        var cambios = new List<string>();
        foreach (var datos in categorias)
        {
            if (datos.Id == 0)
            {
                var nueva = CategoriaGasto.Crear(datos.Nombre);
                if (nueva.EsFalla)
                {
                    return nueva;
                }

                if (!datos.Activa)
                {
                    nueva.Valor.Desactivar();
                }

                gastos.AgregarCategoria(nueva.Valor);
                cambios.Add($"Nueva: {nueva.Valor.Nombre}{(nueva.Valor.Activa ? string.Empty : " (desactivada)")}");
                continue;
            }

            if (!existentes.TryGetValue(datos.Id, out var categoria))
            {
                return Resultado.Falla("categoria-gasto.no-existe", "Una de las categorías ya no existe. Cierra la ventana y vuelve a abrirla.");
            }

            var (nombreAntes, activaAntes) = (categoria.Nombre, categoria.Activa);
            var renombrada = categoria.Renombrar(datos.Nombre);
            if (renombrada.EsFalla)
            {
                return renombrada;
            }

            if (datos.Activa)
            {
                categoria.Activar();
            }
            else
            {
                categoria.Desactivar();
            }

            if (categoria.Nombre != nombreAntes)
            {
                cambios.Add($"{nombreAntes} → {categoria.Nombre}");
            }

            if (categoria.Activa != activaAntes)
            {
                cambios.Add($"{categoria.Nombre}: {(categoria.Activa ? "activada" : "desactivada")}");
            }
        }

        // D-91 (Q-37): cada cambio de categoría queda en la bitácora.
        foreach (var cambio in cambios)
        {
            bitacora.Registrar(AccionBitacora.CategoriaGasto, cambio);
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>Ventana 08c: primer aviso y primer pago, mientras se llena (D-70).</summary>
    public VistaRecurrenteDto VistaRecurrente(FrecuenciaGasto frecuencia, int dia, int avisarDiasAntes)
    {
        var pago = CalendarioGasto.SiguientePago(frecuencia, dia, reloj.HoyLocal);
        var aviso = pago.AddDays(-avisarDiasAntes);
        return new VistaRecurrenteDto(aviso < reloj.HoyLocal ? reloj.HoyLocal : aviso, pago);
    }

    /// <summary>RF-46: solo el Dueño (sección 7). No se registra solo (P-05).</summary>
    public async Task<Resultado> CrearRecurrenteAsync(RecurrenteNuevo datos, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        if (await gastos.CategoriaAsync(datos.CategoriaId, cancelacion) is not { Activa: true })
        {
            return Resultado.Falla("gasto.categoria", "Elige la categoría del gasto.");
        }

        var recurrente = GastoRecurrente.Crear(
            datos.Nombre, datos.CategoriaId, datos.Monto, datos.Aproximado, datos.Frecuencia, datos.Dia, datos.AvisarDiasAntes,
            datos.FormaPagoHabitual, datos.Proveedor, reloj.HoyLocal);
        if (recurrente.EsFalla)
        {
            return recurrente;
        }

        gastos.AgregarRecurrente(recurrente.Valor);
        bitacora.Registrar(AccionBitacora.Gasto, $"Gasto recurrente nuevo: {recurrente.Valor.Nombre}, {recurrente.Valor.Monto}{(recurrente.Valor.Aproximado ? " aprox." : string.Empty)}, primer pago {recurrente.Valor.ProximoPago:dd/MM/yyyy}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>
    /// P-05: el gasto recurrente se confirma al pagarlo, con el monto real, y queda como gasto del día.
    /// Solo el Dueño (sección 7: gastos recurrentes; D-74).
    /// </summary>
    public async Task<Resultado> PagarRecurrenteAsync(int recurrenteId, Dinero montoReal, FormaPago forma, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var contexto = await TurnoDeLaCajaAsync(cancelacion);
        if (contexto.EsFalla)
        {
            return contexto;
        }

        if (forma == FormaPago.Credito)
        {
            return Resultado.Falla("gasto.forma-pago", "Un gasto se paga en efectivo, con tarjeta o por transferencia.");
        }

        var recurrente = await gastos.RecurrenteAsync(recurrenteId, cancelacion);
        if (recurrente is not { Activo: true })
        {
            return Resultado.Falla("recurrente.no-existe", "No encontré ese gasto recurrente.");
        }

        var (usuarioId, turnoId) = contexto.Valor;
        var pagado = recurrente.ProximoPago;
        var gasto = recurrente.ConfirmarPago(montoReal, forma, usuarioId, turnoId, reloj.AhoraUtc);
        if (gasto.EsFalla)
        {
            return gasto;
        }

        gastos.Agregar(gasto.Valor);
        var categoria = await gastos.CategoriaAsync(recurrente.CategoriaGastoId, cancelacion);
        bitacora.Registrar(AccionBitacora.Gasto, $"{Detalle(categoria?.Nombre ?? recurrente.Nombre, gasto.Valor)} (pago del {pagado:dd/MM/yyyy})");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>Pantalla 08b: movimientos del día y el turno abierto en la caja, que es el que afectan.</summary>
    public async Task<Resultado<MovimientosHoyDto>> MovimientosHoyAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<MovimientosHoyDto>("permiso.denegado", SoloDueno);
        }

        var nombres = (await usuarios.ListarActivosAsync(cancelacion)).ToDictionary(u => u.Id, u => u.Nombre);
        var (desde, hasta) = Hoy();
        var movimientos = (await gastos.MovimientosEntreAsync(desde, hasta, cancelacion))
            .Select(m => new MovimientoHoyDto(reloj.ALocal(m.FechaUtc), m.Tipo, m.Motivo, nombres.GetValueOrDefault(m.UsuarioId, string.Empty), m.Monto))
            .ToList();
        var turno = await turnos.ObtenerAbiertoEnLaCajaAsync(cancelacion);
        var textoTurno = turno is null
            ? null
            : $"Turno de {nombres.GetValueOrDefault(turno.UsuarioId, string.Empty)} desde las {reloj.ALocal(turno.AperturaUtc):HH:mm}";
        return Resultado.Exito(new MovimientosHoyDto(movimientos, textoTurno));
    }

    /// <summary>
    /// RF-41, RF-42: retiro del dueño u otro ingreso, siempre en efectivo, en el turno abierto en la caja
    /// (D-33), sea de quien sea (pantalla 08b: "Afecta el corte de hoy"). Un retiro no es un gasto (RN-14).
    /// </summary>
    public async Task<Resultado> RegistrarMovimientoAsync(TipoMovimientoEfectivo tipo, Dinero monto, string? motivo, CancellationToken cancelacion = default)
    {
        if (!EsDueno() || sesion.UsuarioId is not { } usuarioId)
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var turno = await turnos.ObtenerAbiertoEnLaCajaAsync(cancelacion);
        if (turno is null)
        {
            return Resultado.Falla("caja.sin-turno", "No hay un turno abierto en la caja. El movimiento de efectivo se anota en el corte del turno abierto.");
        }

        var movimiento = MovimientoEfectivo.Registrar(turno.Id, tipo, monto, motivo, usuarioId, reloj.AhoraUtc);
        if (movimiento.EsFalla)
        {
            return movimiento;
        }

        gastos.AgregarMovimiento(movimiento.Valor);
        var detalle = movimiento.Valor.Motivo is null ? monto.ToString() : $"{monto}. Motivo: {movimiento.Valor.Motivo}";
        bitacora.Registrar(tipo == TipoMovimientoEfectivo.RetiroDueno ? AccionBitacora.RetiroDueno : AccionBitacora.OtroIngreso, detalle);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.GastosRecurrentesRetirosOtrosIngresos) == Acceso.Permitido;

    // D-72: el gasto entra en el turno abierto en la caja; solo hay uno a la vez (D-33).
    private async Task<Resultado<(int UsuarioId, int TurnoId)>> TurnoDeLaCajaAsync(CancellationToken cancelacion)
    {
        if (sesion.UsuarioId is not { } usuarioId)
        {
            return Resultado.Falla<(int, int)>("sesion.sin-iniciar", "Tu sesión terminó. Vuelve a entrar con tu PIN.");
        }

        var turno = await turnos.ObtenerAbiertoEnLaCajaAsync(cancelacion);
        return turno is null
            ? Resultado.Falla<(int, int)>("caja.sin-turno", "No hay un turno abierto en la caja. Abre la caja para registrar gastos.")
            : Resultado.Exito((usuarioId, turno.Id));
    }

    private (DateTime Desde, DateTime Hasta) Hoy()
    {
        var hoy = reloj.HoyLocal.ToDateTime(TimeOnly.MinValue);
        return (reloj.AUtc(hoy), reloj.AUtc(hoy.AddDays(1)));
    }

    private static string Detalle(string categoria, Gasto gasto) =>
        string.Join(", ", new[] { categoria, gasto.Monto.ToString(), Texto(gasto.FormaPago), gasto.Proveedor, gasto.Comprobante, gasto.Nota }
            .Where(t => !string.IsNullOrEmpty(t)));

    public static string Texto(FormaPago forma) => forma switch
    {
        FormaPago.Efectivo => "Efectivo",
        FormaPago.Tarjeta => "Tarjeta",
        _ => "Transferencia",
    };
}
