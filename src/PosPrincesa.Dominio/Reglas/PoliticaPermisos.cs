using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Dominio.Reglas;

/// <summary>Funciones de la tabla de permisos (CLAUDE.md, sección 7).</summary>
public enum Permiso
{
    AbrirYCerrarSuTurno,
    Vender,
    GestionarPedidos,
    RegistrarAbono,
    EditarDatosCliente,
    CambiarCreditoYPreciosEspeciales,
    DarDeBajaOReactivarCliente,
    RegistrarGasto,
    GastosRecurrentesRetirosOtrosIngresos,
    DescuentoSobreLimite,
    CancelarVentaCobrada,
    PrecioManual,
    CreditoSobreLimite,
    EditarCatalogoYPrecios,
    VerReportesBitacoraAjustesUsuariosRespaldo,
    VerTurnosAnteriores,
}

public enum Acceso
{
    Permitido,

    /// <summary>Se pide el PIN del Dueño en AutorizacionDialog, aunque quien opere sea el Dueño.</summary>
    RequierePinDueno,

    Denegado,
}

public static class PoliticaPermisos
{
    // RN-22 y sección 7. La capa de Aplicación valida con esta tabla; ocultar botones no basta.
    public static Acceso Consultar(Rol rol, Permiso permiso) => permiso switch
    {
        Permiso.AbrirYCerrarSuTurno or
        Permiso.Vender or
        Permiso.GestionarPedidos or
        Permiso.RegistrarAbono or
        Permiso.EditarDatosCliente or
        Permiso.RegistrarGasto => Acceso.Permitido,

        Permiso.DescuentoSobreLimite or
        Permiso.CancelarVentaCobrada or
        Permiso.PrecioManual or
        Permiso.CreditoSobreLimite => Acceso.RequierePinDueno,

        Permiso.CambiarCreditoYPreciosEspeciales or
        Permiso.DarDeBajaOReactivarCliente or
        Permiso.GastosRecurrentesRetirosOtrosIngresos or
        Permiso.EditarCatalogoYPrecios or
        Permiso.VerReportesBitacoraAjustesUsuariosRespaldo or
        Permiso.VerTurnosAnteriores => rol == Rol.Dueno ? Acceso.Permitido : Acceso.Denegado,

        _ => throw new ArgumentOutOfRangeException(nameof(permiso), permiso, "Permiso sin regla."),
    };

    // RN-17: el Cajero solo ve su turno abierto; el Dueño ve todos.
    public static bool PuedeVerTurno(Rol rol, int usuarioId, TurnoCaja turno) =>
        rol == Rol.Dueno || (turno.UsuarioId == usuarioId && turno.EstaAbierto);

    // RN-17: cada quien cierra su propio turno. D-38: el Dueño también puede hacer el corte del
    // turno que otra persona dejó abierto.
    public static bool PuedeCerrarTurno(Rol rol, int usuarioId, TurnoCaja turno) =>
        turno.EstaAbierto && (turno.UsuarioId == usuarioId || rol == Rol.Dueno);
}
