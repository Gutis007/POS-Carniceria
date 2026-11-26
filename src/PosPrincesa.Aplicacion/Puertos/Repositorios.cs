using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Aplicacion.Puertos;

public interface IRepositorioUsuarios
{
    Task<IReadOnlyList<Usuario>> ListarActivosAsync(CancellationToken cancelacion = default);

    Task<Usuario?> ObtenerAsync(int id, CancellationToken cancelacion = default);

    /// <summary>Si otro usuario (activo o no) ya usa ese nombre, sin importar mayúsculas.</summary>
    Task<bool> ExisteNombreAsync(string nombre, int exceptoId, CancellationToken cancelacion = default);

    /// <summary>Activos e inactivos, para la lista de Ajustes (RF-03).</summary>
    Task<IReadOnlyList<Usuario>> ListarTodosAsync(CancellationToken cancelacion = default);

    void Agregar(Usuario usuario);
}

public interface IRepositorioTurnos
{
    Task<TurnoCaja?> ObtenerAbiertoAsync(int usuarioId, CancellationToken cancelacion = default);

    Task<TurnoCaja?> ObtenerAsync(int turnoId, CancellationToken cancelacion = default);

    /// <summary>El turno abierto en la caja, de cualquier usuario (D-33).</summary>
    Task<TurnoCaja?> ObtenerAbiertoEnLaCajaAsync(CancellationToken cancelacion = default);

    void Agregar(TurnoCaja turno);

    /// <summary>Todo lo que mueve dinero dentro del turno, para el corte (RN-10).</summary>
    Task<MovimientosDelTurno> MovimientosAsync(int turnoId, CancellationToken cancelacion = default);
}

public sealed record MovimientosDelTurno(
    IReadOnlyList<Venta> Ventas,
    IReadOnlyList<Abono> Abonos,
    IReadOnlyList<Gasto> Gastos,
    IReadOnlyList<MovimientoEfectivo> Movimientos);

public interface IRepositorioConfiguracion
{
    Task<Configuracion> ObtenerAsync(CancellationToken cancelacion = default);
}

/// <summary>Plantilla de catálogo de Colima (RF-08, D-21).</summary>
public interface IPlantillaCatalogo
{
    Task<bool> CatalogoVacioAsync(CancellationToken cancelacion = default);

    /// <summary>D-45: si el catálogo empezó con la plantilla.</summary>
    Task<bool> PlantillaUsadaAsync(CancellationToken cancelacion = default);

    Task<Resultado> AplicarAsync(CancellationToken cancelacion = default);
}
