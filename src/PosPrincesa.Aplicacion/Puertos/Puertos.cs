using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Puertos;

/// <summary>
/// Fecha y hora actuales. Se guarda todo en UTC y se muestra en hora local (America/Mexico_City).
/// Las pruebas usan un reloj falso para controlar el tiempo.
/// </summary>
public interface IReloj
{
    DateTime AhoraUtc { get; }

    DateTime ALocal(DateTime utc);

    DateTime AUtc(DateTime local);

    DateTime AhoraLocal => ALocal(AhoraUtc);

    DateOnly HoyLocal => DateOnly.FromDateTime(AhoraLocal);
}

/// <summary>Usuario con sesión iniciada; null antes del inicio de sesión.</summary>
public interface ISesionActual
{
    int? UsuarioId { get; }

    Rol? Rol { get; }
}

/// <summary>
/// Confirma juntos todos los cambios de un caso de uso en una sola transacción:
/// la venta, su folio y su registro de bitácora se guardan o se pierden juntos (RN-07, RF-25).
/// </summary>
public interface IUnidadDeTrabajo
{
    Task GuardarAsync(CancellationToken cancelacion = default);

    /// <summary>
    /// Varios guardados en una sola transacción: todo o nada. Sirve cuando un paso necesita el Id que
    /// genera el anterior (al surtir: la venta y luego el pedido ligado a ella, RF-33).
    /// </summary>
    Task EnTransaccionAsync(Func<Task> trabajo, CancellationToken cancelacion = default);
}

/// <summary>Bitácora de solo agregar: no hay métodos para editar ni borrar (RNF-25).</summary>
public interface IAlmacenBitacora
{
    void Agregar(Bitacora registro);

    /// <summary>Registros entre dos instantes UTC (desde incluido, hasta excluido), del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<Bitacora>> EntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default);
}

/// <summary>Un archivo de respaldo (RF-65).</summary>
public sealed record RespaldoInfo(string Ruta, DateTime FechaUtc, long Bytes);

/// <summary>
/// Respaldos con la API de respaldo de SQLite (CLAUDE.md, sección 10): nunca se copia el archivo con la base abierta.
/// </summary>
public interface IAlmacenRespaldos
{
    /// <summary>Carpeta de los respaldos automáticos en esta computadora.</summary>
    string CarpetaAutomaticos { get; }

    /// <summary>Archivo con los datos del negocio (RF-68: se le dice al Dueño dónde están).</summary>
    string ArchivoDatos { get; }

    /// <summary>Guarda un respaldo en la carpeta y revisa que se pueda leer.</summary>
    Task<Resultado<RespaldoInfo>> RespaldarAsync(string carpeta, string nombreArchivo, CancellationToken cancelacion = default);

    /// <summary>Respaldos de la carpeta automática, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<RespaldoInfo>> AutomaticosAsync(CancellationToken cancelacion = default);

    /// <summary>Revisa que el archivo sea un respaldo de este sistema y se pueda leer.</summary>
    Task<Resultado<RespaldoInfo>> RevisarAsync(string archivo, CancellationToken cancelacion = default);

    /// <summary>Reemplaza los datos actuales por los del respaldo y pone al día su estructura.</summary>
    Task<Resultado> RestaurarAsync(string archivo, CancellationToken cancelacion = default);
}

/// <summary>Exportación de documentos (CLAUDE.md, sección 4). Por ahora, el estado de cuenta en PDF (RF-38).</summary>
public interface IExportador
{
    Task<Resultado> EstadoCuentaPdfAsync(Dtos.EstadoCuentaDto estado, string ruta, CancellationToken cancelacion = default);

    /// <summary>RF-63: un libro de Excel con una hoja por tabla (D-80).</summary>
    Task<Resultado> ReporteExcelAsync(string titulo, IReadOnlyList<TablaReporte> tablas, string ruta, CancellationToken cancelacion = default);
}

public interface IGeneradorFolios
{
    /// <summary>El folio que tendrá la siguiente venta o pedido, sin reservarlo (barra de estado, D-53).</summary>
    Task<Folio> ProximoAsync(SerieFolio serie, CancellationToken cancelacion = default);

    /// <summary>
    /// Reserva el siguiente folio de la serie. Queda fijo al llamar a <see cref="IUnidadDeTrabajo.GuardarAsync"/>,
    /// en la misma transacción que la venta o el pedido (RN-07).
    /// </summary>
    Task<Folio> SiguienteAsync(SerieFolio serie, CancellationToken cancelacion = default);
}
