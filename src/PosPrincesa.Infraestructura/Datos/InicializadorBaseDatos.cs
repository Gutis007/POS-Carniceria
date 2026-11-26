using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Infraestructura.Datos.Semilla;
using PosPrincesa.Infraestructura.Respaldo;

namespace PosPrincesa.Infraestructura.Datos;

/// <summary>Prepara la base al arrancar: respaldo, migraciones y semilla base.</summary>
public sealed class InicializadorBaseDatos(PosDbContext contexto, RutasDatos rutas, IReloj reloj)
{
    /// <returns>La ruta del respaldo hecho antes de migrar, o null si no hizo falta.</returns>
    public async Task<string?> PrepararAsync(CancellationToken cancelacion = default)
    {
        Directory.CreateDirectory(rutas.Carpeta);

        // Se revisa antes de abrir la conexión, que crearía un archivo vacío.
        var habiaDatos = File.Exists(rutas.ArchivoDatos);

        string? respaldo = null;
        var pendientes = await contexto.Database.GetPendingMigrationsAsync(cancelacion);
        if (habiaDatos && pendientes.Any())
        {
            // RNF-26: respaldo automático antes de cambiar la estructura de datos.
            respaldo = Path.Combine(rutas.CarpetaRespaldos, $"antes-de-actualizar-{reloj.AhoraLocal:yyyy-MM-dd_HHmmss}.db");
            await contexto.Database.CloseConnectionAsync();
            RespaldoSqlite.Copiar(rutas.ArchivoDatos, respaldo);
        }

        await contexto.Database.MigrateAsync(cancelacion);
        await SemillaBase.AplicarAsync(contexto, cancelacion);
        return respaldo;
    }
}
