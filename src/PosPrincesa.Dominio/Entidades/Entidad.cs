namespace PosPrincesa.Dominio.Entidades;

/// <summary>
/// Base de las entidades. El Id lo asigna el almacenamiento al guardar; vale 0 mientras no se guarda.
/// Los constructores privados sin parámetros existen para que EF Core pueda reconstruir las entidades.
/// </summary>
public abstract class Entidad
{
    public int Id { get; protected set; }
}
