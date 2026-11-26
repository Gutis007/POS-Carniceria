using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Ventana AutorizacionDialog (sección 7): el Dueño escribe su PIN para permitir una acción.
/// Se concede o se niega, y en ambos casos queda en la bitácora quién pidió y quién respondió.
/// </summary>
public sealed class AutorizacionService(
    IRepositorioUsuarios usuarios,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora)
{
    /// <param name="accion">Constante de <see cref="AccionBitacora"/> con lo que se pide, por ejemplo un descuento.</param>
    /// <param name="detalle">Qué se autoriza, por ejemplo "T-0123, 15 % ($132.49)".</param>
    /// <returns>El Id del Dueño que autorizó.</returns>
    public async Task<Resultado<int>> AutorizarAsync(string pin, string accion, string detalle, CancellationToken cancelacion = default)
    {
        var duenos = (await usuarios.ListarActivosAsync(cancelacion))
            .Where(u => u.Rol == Rol.Dueno && u.TienePin)
            .ToList();

        var autorizo = ValidadorPin.Validar(pin).EsExito
            ? duenos.FirstOrDefault(d => ProtectorPin.Verificar(pin, d.HashPin))
            : null;

        if (autorizo is null)
        {
            bitacora.Registrar(accion, $"Autorización negada: {detalle}");
            await unidadDeTrabajo.GuardarAsync(cancelacion);
            return Resultado.Falla<int>("autorizacion.pin", "El PIN del dueño no es correcto. No se autorizó.");
        }

        bitacora.Registrar(accion, $"Autorizado: {detalle}", autorizo.Id);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(autorizo.Id);
    }
}
