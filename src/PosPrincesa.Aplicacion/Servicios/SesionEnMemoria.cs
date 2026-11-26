using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>Sesión de la única computadora del negocio. La llena <see cref="UsuarioService"/>.</summary>
public sealed class SesionEnMemoria : ISesionActual
{
    public int? UsuarioId { get; private set; }

    public Rol? Rol { get; private set; }

    public string? Nombre { get; private set; }

    public void Iniciar(int usuarioId, Rol rol, string nombre = "")
    {
        UsuarioId = usuarioId;
        Rol = rol;
        Nombre = nombre;
    }

    public void Cerrar()
    {
        UsuarioId = null;
        Rol = null;
        Nombre = null;
    }
}
