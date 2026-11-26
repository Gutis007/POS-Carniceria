using Microsoft.Data.Sqlite;

namespace PosPrincesa.Infraestructura.Respaldo;

public static class RespaldoSqlite
{
    /// <summary>
    /// Copia la base con la API de respaldo de SQLite. Nunca se copia el archivo directamente
    /// con la base abierta (CLAUDE.md, sección 10): con WAL quedaría incompleto.
    /// </summary>
    public static void Copiar(string archivoOrigen, string archivoDestino)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(archivoDestino))!);

        using var origen = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = archivoOrigen,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        using var destino = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = archivoDestino,
            Pooling = false,
        }.ToString());

        origen.Open();
        destino.Open();

        // La API de respaldo no espera si otra conexión tiene el archivo bloqueado un instante (por ejemplo,
        // al escribir o al cerrar y consolidar el WAL): devuelve "database is locked". Se reintenta un poco.
        for (var intento = 1; ; intento++)
        {
            try
            {
                origen.BackupDatabase(destino);
                return;
            }
            catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6 && intento < Reintentos)
            {
                Thread.Sleep(200);
            }
        }
    }

    private const int Reintentos = 25;
}
