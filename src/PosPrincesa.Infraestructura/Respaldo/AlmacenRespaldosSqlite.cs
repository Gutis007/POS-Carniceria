using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Infraestructura.Datos;
using PosPrincesa.Infraestructura.Datos.Semilla;

namespace PosPrincesa.Infraestructura.Respaldo;

/// <summary>
/// Respaldos con la API de respaldo de SQLite (CLAUDE.md, sección 10). La revisión abre el archivo en
/// modo de solo lectura y pide a SQLite que revise su integridad.
/// </summary>
public sealed class AlmacenRespaldosSqlite(RutasDatos rutas) : IAlmacenRespaldos
{
    public string CarpetaAutomaticos => rutas.CarpetaRespaldos;

    public string ArchivoDatos => rutas.ArchivoDatos;

    public Task<Resultado<RespaldoInfo>> RespaldarAsync(string carpeta, string nombreArchivo, CancellationToken cancelacion = default) =>
        Task.Run(() =>
        {
            var destino = Path.Combine(carpeta, nombreArchivo);
            try
            {
                Directory.CreateDirectory(carpeta);
                RespaldoSqlite.Copiar(rutas.ArchivoDatos, destino);
                SqliteConnection.ClearAllPools();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
            {
                return Resultado.Falla<RespaldoInfo>("respaldo.guardar",
                    $"No se pudo guardar el respaldo en {carpeta}. Revisa que la memoria esté conectada y tenga espacio. ({error.Message})");
            }

            var revisado = Revisar(destino);
            return revisado.EsFalla
                ? Resultado.Falla<RespaldoInfo>("respaldo.revision", $"El respaldo se guardó, pero no se pudo leer de vuelta. Hazlo otra vez. ({revisado.MensajeError})")
                : revisado;
        }, cancelacion);

    public Task<IReadOnlyList<RespaldoInfo>> AutomaticosAsync(CancellationToken cancelacion = default) =>
        Task.Run<IReadOnlyList<RespaldoInfo>>(() =>
        {
            if (!Directory.Exists(CarpetaAutomaticos))
            {
                return [];
            }

            return new DirectoryInfo(CarpetaAutomaticos).GetFiles("*.db")
                .Select(f => new RespaldoInfo(f.FullName, f.LastWriteTimeUtc, f.Length))
                .OrderByDescending(r => r.FechaUtc)
                .ToList();
        }, cancelacion);

    public Task<Resultado<RespaldoInfo>> RevisarAsync(string archivo, CancellationToken cancelacion = default) =>
        Task.Run(() => Revisar(archivo), cancelacion);

    private static Resultado<RespaldoInfo> Revisar(string archivo)
    {
        if (!File.Exists(archivo))
        {
            return Resultado.Falla<RespaldoInfo>("respaldo.no-existe", "No encontré ese archivo. Revisa que la memoria esté conectada.");
        }

        try
        {
            using (var conexion = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = archivo,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString()))
            {
                conexion.Open();
                using var integridad = conexion.CreateCommand();
                integridad.CommandText = "PRAGMA quick_check;";
                if (integridad.ExecuteScalar() as string != "ok")
                {
                    return Resultado.Falla<RespaldoInfo>("respaldo.danado", "Ese respaldo está dañado y no se puede usar. Elige otro.");
                }

                using var tablas = conexion.CreateCommand();
                tablas.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Ventas', 'Configuracion', '__EFMigrationsHistory');";
                if (Convert.ToInt32(tablas.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) != 3)
                {
                    return Resultado.Falla<RespaldoInfo>("respaldo.ajeno", "Ese archivo no es un respaldo de este punto de venta.");
                }
            }

            var info = new FileInfo(archivo);
            return Resultado.Exito(new RespaldoInfo(info.FullName, info.LastWriteTimeUtc, info.Length));
        }
        catch (SqliteException)
        {
            return Resultado.Falla<RespaldoInfo>("respaldo.ajeno", "Ese archivo no es un respaldo de este punto de venta, o está dañado.");
        }
    }

    /// <summary>
    /// Copia el respaldo sobre los datos actuales con la API de respaldo (no se copia el archivo) y luego
    /// pone al día su estructura con las migraciones, por si es de una versión anterior.
    /// </summary>
    public async Task<Resultado> RestaurarAsync(string archivo, CancellationToken cancelacion = default)
    {
        try
        {
            await Task.Run(() =>
            {
                SqliteConnection.ClearAllPools();
                RespaldoSqlite.Copiar(archivo, rutas.ArchivoDatos);
                SqliteConnection.ClearAllPools();
            }, cancelacion);

            var opciones = new DbContextOptionsBuilder<PosDbContext>();
            ServiciosInfraestructura.ConfigurarSqlite(opciones, rutas.CadenaConexion);
            await using var contexto = new PosDbContext(opciones.Options);
            await contexto.Database.MigrateAsync(cancelacion);
            await SemillaBase.AplicarAsync(contexto, cancelacion);
            return Resultado.Exito();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException or InvalidOperationException)
        {
            return Resultado.Falla("respaldo.restaurar",
                $"No se pudo restaurar. Cierra el programa, ábrelo otra vez y vuelve a intentarlo; tu información anterior quedó guardada en un respaldo. ({error.Message})");
        }
    }
}
