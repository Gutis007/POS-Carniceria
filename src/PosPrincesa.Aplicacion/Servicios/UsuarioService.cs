using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>Acceso con PIN (RF-01, RF-02) y administración de usuarios en Ajustes (RF-03), solo el Dueño.</summary>
public sealed class UsuarioService(
    IRepositorioUsuarios usuarios,
    IRepositorioTurnos turnos,
    IRepositorioConfiguracion configuracion,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    public async Task<DatosAccesoDto> DatosAccesoAsync(CancellationToken cancelacion = default)
    {
        var activos = await usuarios.ListarActivosAsync(cancelacion);
        var config = await configuracion.ObtenerAsync(cancelacion);

        // Como en el prototipo: primero los cajeros y al final el Dueño.
        var lista = activos
            .OrderBy(u => u.Rol == Rol.Dueno)
            .ThenBy(u => u.Nombre)
            .Select(u => new UsuarioAccesoDto(u.Id, u.Nombre, u.Rol, u.TienePin))
            .ToList();

        return new DatosAccesoDto(config.NombreNegocio, lista);
    }

    public async Task<Resultado<SesionIniciadaDto>> IniciarSesionAsync(int usuarioId, string pin, CancellationToken cancelacion = default)
    {
        var usuario = await usuarios.ObtenerAsync(usuarioId, cancelacion);
        if (usuario is not { Activo: true })
        {
            return Resultado.Falla<SesionIniciadaDto>("acceso.usuario-inactivo", "Ese usuario ya no está activo. Pide ayuda al dueño.");
        }

        if (!usuario.TienePin)
        {
            return Resultado.Falla<SesionIniciadaDto>("acceso.sin-pin", $"{usuario.Nombre} todavía no tiene PIN. Primero créalo.");
        }

        if (ValidadorPin.Validar(pin).EsFalla || !ProtectorPin.Verificar(pin, usuario.HashPin))
        {
            return Resultado.Falla<SesionIniciadaDto>("acceso.pin-incorrecto", "El PIN no es correcto. Inténtalo otra vez.");
        }

        sesion.Iniciar(usuario.Id, usuario.Rol, usuario.Nombre);
        bitacora.Registrar(AccionBitacora.InicioSesion, $"{usuario.Nombre} ({Texto(usuario.Rol)})");
        await unidadDeTrabajo.GuardarAsync(cancelacion);

        var turno = await turnos.ObtenerAbiertoAsync(usuario.Id, cancelacion);
        return Resultado.Exito(new SesionIniciadaDto(usuario.Id, usuario.Nombre, usuario.Rol, turno is null ? null : ATurnoDto(turno, usuario, reloj)));
    }

    /// <summary>
    /// El Dueño de la semilla fija su PIN la primera vez que entra (CLAUDE.md, sección 10) y escribe
    /// su nombre (D-44).
    /// </summary>
    public async Task<Resultado> CrearPinInicialAsync(int usuarioId, string nombre, string pin, string confirmacion, CancellationToken cancelacion = default)
    {
        var nombreValido = Usuario.ValidarNombre(nombre);
        if (nombreValido.EsFalla)
        {
            return nombreValido;
        }

        var formato = ValidadorPin.ValidarNuevo(pin, confirmacion);
        if (formato.EsFalla)
        {
            return formato;
        }

        if (await usuarios.ExisteNombreAsync(nombre, usuarioId, cancelacion))
        {
            return Resultado.Falla("usuario.nombre-repetido", $"Ya hay un usuario que se llama {nombre.Trim()}. Escribe otro nombre.");
        }

        var usuario = await usuarios.ObtenerAsync(usuarioId, cancelacion);
        if (usuario is not { Activo: true })
        {
            return Resultado.Falla("acceso.usuario-inactivo", "Ese usuario ya no está activo.");
        }

        var resultado = usuario.ConfigurarPrimerIngreso(nombre, ProtectorPin.Proteger(pin));
        if (resultado.EsExito)
        {
            await unidadDeTrabajo.GuardarAsync(cancelacion);
        }

        return resultado;
    }

    public void CerrarSesion() => sesion.Cerrar();

    // ============ Ajustes · Usuarios (RF-03) ============

    private const string SoloDueno = "Solo el dueño administra los usuarios.";

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.VerReportesBitacoraAjustesUsuariosRespaldo) == Acceso.Permitido;

    public async Task<IReadOnlyList<UsuarioListaDto>> ListaAsync(CancellationToken cancelacion = default) =>
        (await usuarios.ListarTodosAsync(cancelacion))
            .OrderByDescending(u => u.Activo).ThenBy(u => u.Rol == Rol.Dueno).ThenBy(u => u.Id)
            .Select(u => new UsuarioListaDto(u.Id, u.Nombre, u.Rol, u.Activo, u.Id == sesion.UsuarioId))
            .ToList();

    /// <summary>Ventana 12b. El Dueño puede crear cajeros y otros dueños.</summary>
    public async Task<Resultado> CrearAsync(string nombre, Rol rol, string pin, string confirmacion, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var nombreValido = Usuario.ValidarNombre(nombre);
        if (nombreValido.EsFalla)
        {
            return Resultado.Falla("usuario.sin-nombre", "Escribe el nombre del usuario.");
        }

        var formato = ValidadorPin.ValidarNuevo(pin, confirmacion);
        if (formato.EsFalla)
        {
            return formato;
        }

        if (await usuarios.ExisteNombreAsync(nombre, 0, cancelacion))
        {
            return Resultado.Falla("usuario.nombre-repetido", $"Ya hay un usuario que se llama {nombre.Trim()}. Escribe otro nombre, por ejemplo con su apellido.");
        }

        var nuevo = Usuario.Crear(nombre, rol, ProtectorPin.Proteger(pin));
        if (nuevo.EsFalla)
        {
            return nuevo;
        }

        usuarios.Agregar(nuevo.Valor);
        bitacora.Registrar(AccionBitacora.UsuarioCreado, $"{nuevo.Valor.Nombre} · {Texto(rol)}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>Ventana 12c. PENDIENTE-CONFIRMAR (P-06): pide el PIN del dueño que tiene la sesión.</summary>
    public async Task<Resultado> RestablecerPinAsync(int usuarioId, string pin, string confirmacion, string pinDueno, CancellationToken cancelacion = default)
    {
        if (!EsDueno() || sesion.UsuarioId is not { } duenoId)
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var formato = ValidadorPin.ValidarNuevo(pin, confirmacion);
        if (formato.EsFalla)
        {
            return formato;
        }

        var dueno = await usuarios.ObtenerAsync(duenoId, cancelacion);
        if (dueno is null || !ProtectorPin.Verificar(pinDueno ?? string.Empty, dueno.HashPin))
        {
            return Resultado.Falla("usuario.pin-dueno", "El PIN del dueño no es correcto. Escríbelo de nuevo.");
        }

        var usuario = await usuarios.ObtenerAsync(usuarioId, cancelacion);
        if (usuario is null)
        {
            return Resultado.Falla("usuario.no-existe", "No encontré ese usuario.");
        }

        var restablecido = usuario.RestablecerPin(ProtectorPin.Proteger(pin), dueno);
        if (restablecido.EsFalla)
        {
            return restablecido;
        }

        bitacora.Registrar(AccionBitacora.PinRestablecido, usuario.Nombre, dueno.Id);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>
    /// Ventana 12d. PENDIENTE-CONFIRMAR (P-07): no con turno abierto. Tampoco a uno mismo ni al último dueño
    /// activo, porque nadie podría volver a entrar a Ajustes (D-86).
    /// </summary>
    public async Task<Resultado> DesactivarAsync(int usuarioId, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var usuario = await usuarios.ObtenerAsync(usuarioId, cancelacion);
        if (usuario is not { Activo: true })
        {
            return Resultado.Falla("usuario.no-existe", "Ese usuario ya está desactivado.");
        }

        if (usuario.Id == sesion.UsuarioId)
        {
            return Resultado.Falla("usuario.uno-mismo", "No puedes desactivar tu propio usuario.");
        }

        if (usuario.Rol == Rol.Dueno && (await usuarios.ListarActivosAsync(cancelacion)).Count(u => u.Rol == Rol.Dueno) == 1)
        {
            return Resultado.Falla("usuario.ultimo-dueno", "Debe quedar al menos un dueño activo.");
        }

        var abierto = await turnos.ObtenerAbiertoAsync(usuario.Id, cancelacion) is not null;
        var desactivado = usuario.Desactivar(abierto);
        if (desactivado.EsFalla)
        {
            return desactivado;
        }

        bitacora.Registrar(AccionBitacora.UsuarioDesactivado, $"{usuario.Nombre} · {Texto(usuario.Rol)}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>
    /// Ventana 12d: "puedes volver a activarlo desde esta misma lista". No va a la bitácora (D-91).
    /// </summary>
    public async Task<Resultado> ReactivarAsync(int usuarioId, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var usuario = await usuarios.ObtenerAsync(usuarioId, cancelacion);
        if (usuario is null)
        {
            return Resultado.Falla("usuario.no-existe", "No encontré ese usuario.");
        }

        usuario.Reactivar();
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>
    /// "Cambiar mi PIN" (pantalla 12): pide el PIN actual (D-86). No va a la bitácora (D-91).
    /// </summary>
    public async Task<Resultado> CambiarMiPinAsync(string actual, string pin, string confirmacion, CancellationToken cancelacion = default)
    {
        if (sesion.UsuarioId is not { } id || await usuarios.ObtenerAsync(id, cancelacion) is not { } usuario)
        {
            return Resultado.Falla("acceso.sin-sesion", "Inicia sesión otra vez.");
        }

        if (!ProtectorPin.Verificar(actual ?? string.Empty, usuario.HashPin))
        {
            return Resultado.Falla("usuario.pin-actual", "Tu PIN actual no es correcto.");
        }

        var formato = ValidadorPin.ValidarNuevo(pin, confirmacion);
        if (formato.EsFalla)
        {
            return formato;
        }

        var cambiado = usuario.RestablecerPin(ProtectorPin.Proteger(pin), usuario);
        if (cambiado.EsFalla)
        {
            return cambiado;
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public static string Texto(Rol rol) => rol == Rol.Dueno ? "Dueño" : "Cajero";

    internal static TurnoDto ATurnoDto(TurnoCaja turno, Usuario usuario, IReloj reloj) =>
        new(turno.Id, usuario.Id, usuario.Nombre, usuario.Rol, reloj.ALocal(turno.AperturaUtc), turno.FondoInicial);
}
