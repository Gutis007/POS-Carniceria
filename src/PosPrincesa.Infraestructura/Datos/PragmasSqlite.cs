using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace PosPrincesa.Infraestructura.Datos;

/// <summary>
/// D-18: en cada conexión, WAL para que leer no bloquee escribir, synchronous=FULL para que una
/// venta confirmada sobreviva a un apagón (RF-25) y llaves foráneas activas.
/// </summary>
public sealed class PragmasSqlite : DbConnectionInterceptor
{
    private const string Pragmas = "PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON;";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (EsSoloLectura(connection))
        {
            return;
        }

        using var comando = connection.CreateCommand();
        comando.CommandText = Pragmas;
        comando.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (EsSoloLectura(connection))
        {
            return;
        }

        await using var comando = connection.CreateCommand();
        comando.CommandText = Pragmas;
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    // EF Core abre una conexión de solo lectura para revisar si la base existe; ahí no se puede cambiar el modo.
    private static bool EsSoloLectura(DbConnection connection) =>
        new SqliteConnectionStringBuilder(connection.ConnectionString).Mode == SqliteOpenMode.ReadOnly;
}
