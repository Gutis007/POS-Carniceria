using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// D-111: báscula por puerto serie (versión 2). Cualquiera con sesión pesa en la ventana de cantidad; solo el Dueño
/// la configura y la prueba en Ajustes (sección 7), y el cambio queda en la bitácora (D-91).
/// </summary>
public sealed class BasculaService(
    IFuentePeso fuente,
    IRepositorioConfiguracion configuracion,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    ISesionActual sesion)
{
    private const string SoloDueno = "Solo el dueño configura la báscula.";

    public static IReadOnlyList<int> Velocidades { get; } = [1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200];

    public async Task<LecturaPeso> LeerAsync(CancellationToken cancelacion = default) =>
        sesion.UsuarioId is null ? LecturaPeso.ConProblema("Inicia sesión para pesar.") : await fuente.LeerAsync(cancelacion);

    public async Task<Resultado<BasculaDto>> PantallaAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<BasculaDto>("permiso.denegado", SoloDueno);
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        return Resultado.Exito(new BasculaDto(c.BasculaPuerto, c.BasculaBaudios, c.BasculaComando, fuente.PuertosDisponibles()));
    }

    public async Task<Resultado> GuardarAsync(string? puerto, int baudios, string? comando, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        if (!Velocidades.Contains(baudios))
        {
            return Resultado.Falla("bascula.velocidad", "Elige la velocidad de la lista. Viene en el manual de la báscula; la más común es 9600.");
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        var antes = Describir(c.BasculaPuerto, c.BasculaBaudios, c.BasculaComando);
        c.BasculaPuerto = string.IsNullOrWhiteSpace(puerto) ? null : puerto.Trim();
        c.BasculaBaudios = baudios;
        c.BasculaComando = string.IsNullOrEmpty(comando) ? null : comando;
        var despues = Describir(c.BasculaPuerto, c.BasculaBaudios, c.BasculaComando);
        if (antes != despues)
        {
            bitacora.Registrar(AccionBitacora.AjustesCambiados, $"Báscula: {antes} → {despues}");
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public async Task<Resultado<LecturaPeso>> ProbarAsync(string? puerto, int baudios, string? comando, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<LecturaPeso>("permiso.denegado", SoloDueno);
        }

        if (string.IsNullOrWhiteSpace(puerto))
        {
            return Resultado.Falla<LecturaPeso>("bascula.sin-puerto", "Elige el puerto donde está conectada la báscula.");
        }

        return Resultado.Exito(await fuente.ProbarAsync(puerto.Trim(), baudios, comando, cancelacion));
    }

    private static string Describir(string? puerto, int baudios, string? comando) =>
        puerto is null ? "sin báscula" : $"{puerto}, {baudios}, {(comando is null ? "sin comando" : $"comando {comando}")}";

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.VerReportesBitacoraAjustesUsuariosRespaldo) == Acceso.Permitido;
}
