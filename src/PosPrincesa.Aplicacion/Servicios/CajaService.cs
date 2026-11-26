using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>Apertura de caja (RF-39) y corte del turno (RF-40). Cada quien opera su turno (RN-17), hay un solo turno abierto a la vez (D-33) y el Dueño puede cerrar el que otra persona dejó abierto (D-38).</summary>
public sealed class CajaService(
    IRepositorioTurnos turnos,
    IRepositorioUsuarios usuarios,
    IRepositorioConfiguracion configuracion,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    public async Task<Resultado<TurnoDto?>> TurnoAbiertoAsync(CancellationToken cancelacion = default)
    {
        var usuario = await UsuarioDeLaSesionAsync(cancelacion);
        if (usuario is null)
        {
            return Resultado.Falla<TurnoDto?>("sesion.sin-iniciar", SinSesion);
        }

        var turno = await turnos.ObtenerAbiertoAsync(usuario.Id, cancelacion);
        return Resultado.Exito(turno is null ? null : UsuarioService.ATurnoDto(turno, usuario, reloj));
    }

    /// <summary>
    /// El turno abierto en la caja, sea de quien sea (D-33). Al entrar, si es de otra persona, el
    /// Dueño elige entre hacer su corte o entrar sin vender (D-38); el Cajero solo ve el aviso.
    /// </summary>
    public async Task<Resultado<TurnoDto?>> TurnoAbiertoEnLaCajaAsync(CancellationToken cancelacion = default)
    {
        if (await UsuarioDeLaSesionAsync(cancelacion) is null)
        {
            return Resultado.Falla<TurnoDto?>("sesion.sin-iniciar", SinSesion);
        }

        var turno = await turnos.ObtenerAbiertoEnLaCajaAsync(cancelacion);
        if (turno is null)
        {
            return Resultado.Exito<TurnoDto?>(null);
        }

        var titular = await usuarios.ObtenerAsync(turno.UsuarioId, cancelacion);
        return Resultado.Exito<TurnoDto?>(UsuarioService.ATurnoDto(turno, titular!, reloj));
    }

    /// <summary>Montos rápidos de la ventana "Abrir caja" (D-43).</summary>
    public async Task<IReadOnlyList<Dinero>> MontosRapidosAsync(CancellationToken cancelacion = default) =>
        (await configuracion.ObtenerAsync(cancelacion)).MontosRapidos;

    /// <summary>Si quien tiene la sesión puede abrir caja ahora (D-33), para avisar antes de pedir el fondo.</summary>
    public async Task<Resultado> VerificarAperturaAsync(CancellationToken cancelacion = default)
    {
        var usuario = await UsuarioDeLaSesionAsync(cancelacion);
        return usuario is null
            ? Resultado.Falla("sesion.sin-iniciar", SinSesion)
            : await PuedeAbrirAsync(usuario, cancelacion);
    }

    public async Task<Resultado<TurnoDto>> AbrirCajaAsync(Dinero fondoInicial, CancellationToken cancelacion = default)
    {
        var usuario = await UsuarioDeLaSesionAsync(cancelacion);
        if (usuario is null)
        {
            return Resultado.Falla<TurnoDto>("sesion.sin-iniciar", SinSesion);
        }

        var permitido = await PuedeAbrirAsync(usuario, cancelacion);
        if (permitido.EsFalla)
        {
            return Resultado<TurnoDto>.DesdeFalla(permitido);
        }

        var turno = TurnoCaja.Abrir(usuario.Id, fondoInicial, reloj.AhoraUtc);
        if (turno.EsFalla)
        {
            return Resultado<TurnoDto>.DesdeFalla(turno);
        }

        turnos.Agregar(turno.Valor);
        bitacora.Registrar(AccionBitacora.AperturaCaja, $"Fondo inicial {fondoInicial}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(UsuarioService.ATurnoDto(turno.Valor, usuario, reloj));
    }

    /// <param name="turnoId">Nulo para el turno propio; el de otra persona solo lo pide el Dueño (D-38).</param>
    public async Task<Resultado<CorteDto>> CorteAsync(int? turnoId = null, CancellationToken cancelacion = default)
    {
        var contexto = await TurnoParaCorteAsync(turnoId, cancelacion);
        if (contexto.EsFalla)
        {
            return Resultado<CorteDto>.DesdeFalla(contexto);
        }

        var (_, usuario, turno) = contexto.Valor;
        var movimientos = await turnos.MovimientosAsync(turno.Id, cancelacion);
        var resumen = Resumir(turno, movimientos);

        Dinero Cobradas(FormaPago forma) => Dinero.Suma(movimientos.Ventas
            .Where(v => v.Estado == EstadoVenta.Cobrada && v.FormaPago == forma)
            .Select(v => v.Total));

        return Resultado.Exito(new CorteDto(
            UsuarioService.ATurnoDto(turno, usuario, reloj),
            resumen.FondoInicial,
            resumen.VentasEfectivo,
            resumen.AbonosEfectivo,
            resumen.OtrosIngresos,
            resumen.GastosEfectivo,
            resumen.RetirosDueno,
            CalculadoraCorte.EfectivoEsperado(resumen),
            Cobradas(FormaPago.Tarjeta),
            Cobradas(FormaPago.Transferencia),
            Cobradas(FormaPago.Credito)));
    }

    /// <summary>RN-10, para mostrar la diferencia mientras se escribe el efectivo contado.</summary>
    public static Dinero Diferencia(Dinero efectivoContado, Dinero efectivoEsperado) =>
        CalculadoraCorte.Diferencia(efectivoContado, efectivoEsperado);

    /// <summary>
    /// Cierra el turno (RF-40). El efectivo esperado se vuelve a calcular aquí, no se toma de la pantalla.
    /// Si es el turno propio, también se cierra la sesión; si el Dueño cerró el de otra persona (D-38), su sesión sigue.
    /// </summary>
    public async Task<Resultado<CorteCerradoDto>> CerrarTurnoAsync(
        Dinero efectivoContado, string? motivo, int? turnoId = null, CancellationToken cancelacion = default)
    {
        var contexto = await TurnoParaCorteAsync(turnoId, cancelacion);
        if (contexto.EsFalla)
        {
            return Resultado<CorteCerradoDto>.DesdeFalla(contexto);
        }

        var (quienCierra, titular, turno) = contexto.Valor;
        var ajeno = titular.Id != quienCierra.Id;
        var esperado = CalculadoraCorte.EfectivoEsperado(Resumir(turno, await turnos.MovimientosAsync(turno.Id, cancelacion)));

        var cierre = turno.Cerrar(esperado, efectivoContado, motivo, reloj.AhoraUtc);
        if (cierre.EsFalla)
        {
            return Resultado<CorteCerradoDto>.DesdeFalla(cierre);
        }

        var detalle = $"Esperado {esperado}, contado {efectivoContado}, diferencia {turno.Diferencia}";
        if (ajeno)
        {
            // La bitácora anota quién cerró (la sesión) y de quién era el turno.
            detalle = $"Turno de {titular.Nombre} abierto a las {reloj.ALocal(turno.AperturaUtc):HH:mm}, cerrado por {quienCierra.Nombre}. {detalle}";
        }

        bitacora.Registrar(AccionBitacora.CorteCaja, turno.Motivo is null ? detalle : $"{detalle}. Motivo: {turno.Motivo}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);

        if (!ajeno)
        {
            sesion.Cerrar();
        }

        return Resultado.Exito(new CorteCerradoDto(esperado, efectivoContado, turno.Diferencia!.Value, SesionCerrada: !ajeno));
    }

    private const string SinSesion = "Tu sesión terminó. Vuelve a entrar con tu PIN.";

    private static MovimientosTurno Resumir(TurnoCaja turno, MovimientosDelTurno m) =>
        CalculadoraCorte.Resumir(turno.FondoInicial, m.Ventas, m.Abonos, m.Gastos, m.Movimientos);

    // D-33 (Q-06): un solo turno abierto a la vez en la caja.
    private async Task<Resultado> PuedeAbrirAsync(Usuario usuario, CancellationToken cancelacion)
    {
        var abierto = await turnos.ObtenerAbiertoEnLaCajaAsync(cancelacion);
        var titular = abierto is null ? null : await usuarios.ObtenerAsync(abierto.UsuarioId, cancelacion);
        return PoliticaCaja.PuedeAbrir(
            usuario.Id, abierto, titular?.Nombre, abierto is null ? default : reloj.ALocal(abierto.AperturaUtc));
    }

    private async Task<Usuario?> UsuarioDeLaSesionAsync(CancellationToken cancelacion) =>
        sesion.UsuarioId is { } id ? await usuarios.ObtenerAsync(id, cancelacion) : null;

    // RN-17: sin turnoId, el corte es del turno abierto de quien tiene la sesión. D-38: con turnoId,
    // el Dueño hace el corte del turno que otra persona dejó abierto.
    private async Task<Resultado<(Usuario QuienCierra, Usuario Titular, TurnoCaja Turno)>> TurnoParaCorteAsync(
        int? turnoId, CancellationToken cancelacion)
    {
        var usuario = await UsuarioDeLaSesionAsync(cancelacion);
        if (usuario is null)
        {
            return Resultado.Falla<(Usuario, Usuario, TurnoCaja)>("sesion.sin-iniciar", SinSesion);
        }

        var turno = turnoId is { } id
            ? await turnos.ObtenerAsync(id, cancelacion)
            : await turnos.ObtenerAbiertoAsync(usuario.Id, cancelacion);

        if (turno is null || !turno.EstaAbierto)
        {
            return turnoId is null
                ? Resultado.Falla<(Usuario, Usuario, TurnoCaja)>("caja.sin-turno", "No tienes un turno abierto. Abre la caja para empezar.")
                : Resultado.Falla<(Usuario, Usuario, TurnoCaja)>("caja.turno-cerrado", "Ese turno ya está cerrado.");
        }

        if (!PoliticaPermisos.PuedeCerrarTurno(usuario.Rol, usuario.Id, turno))
        {
            return Resultado.Falla<(Usuario, Usuario, TurnoCaja)>(
                "permiso.denegado", "Solo el Dueño puede hacer el corte del turno de otra persona.");
        }

        var titular = turno.UsuarioId == usuario.Id ? usuario : await usuarios.ObtenerAsync(turno.UsuarioId, cancelacion);
        return Resultado.Exito((usuario, titular!, turno));
    }
}
