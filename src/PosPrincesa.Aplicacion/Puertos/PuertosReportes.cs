using PosPrincesa.Dominio.Entidades;

namespace PosPrincesa.Aplicacion.Puertos;

/// <summary>Consultas de solo lectura para Reportes (RF-54 a RF-63). Los instantes son UTC: desde incluido, hasta excluido.</summary>
public interface IConsultasReportes
{
    /// <summary>Ventas cobradas en el periodo (también las que se cancelaron después), con sus renglones.</summary>
    Task<IReadOnlyList<Venta>> VentasCobradasEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    Task<int> VentasCanceladasEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    Task<IReadOnlyList<Abono>> AbonosEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    /// <summary>Turnos cerrados en el periodo, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<TurnoCaja>> CortesEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    Task<TurnoCaja?> UltimoCorteAsync(CancellationToken cancelacion = default);

    Task<IReadOnlyList<TurnoCaja>> TurnosAsync(IReadOnlyCollection<int> ids, CancellationToken cancelacion = default);

    Task<int> EnBitacoraEntreAsync(string accion, DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);

    /// <summary>Nombres de todos los usuarios, también los desactivados, porque aparecen en ventas viejas.</summary>
    Task<IReadOnlyDictionary<int, string>> NombresUsuariosAsync(CancellationToken cancelacion = default);
}

/// <summary>Una tabla de un reporte para exportar a Excel (RF-63). Los montos van como decimal.</summary>
public sealed record TablaReporte(string Titulo, IReadOnlyList<string> Columnas, IReadOnlyList<IReadOnlyList<object?>> Filas);
