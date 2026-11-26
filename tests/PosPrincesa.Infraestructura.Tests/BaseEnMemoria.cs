using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Infraestructura.Datos;

namespace PosPrincesa.Infraestructura.Tests;

/// <summary>
/// Base SQLite en memoria con la migración real aplicada (incluye los triggers de la bitácora).
/// Cada <see cref="NuevoContexto"/> comparte la misma conexión, así que los datos se ven entre contextos.
/// </summary>
public sealed class BaseEnMemoria : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:;Foreign Keys=True");

    public BaseEnMemoria()
    {
        _conexion.Open();
        using var contexto = NuevoContexto();
        contexto.Database.Migrate();
    }

    public SqliteConnection Conexion => _conexion;

    public PosDbContext NuevoContexto() => new(new DbContextOptionsBuilder<PosDbContext>()
        .UseSqlite(_conexion)
        .AddInterceptors(new PragmasSqlite())
        .Options);

    public void Dispose() => _conexion.Dispose();
}

public sealed class RelojFijo(DateTime ahoraUtc) : IReloj
{
    private readonly RelojSistema _zona = new();

    public DateTime AhoraUtc { get; set; } = ahoraUtc;

    public DateTime ALocal(DateTime utc) => _zona.ALocal(utc);

    public DateTime AUtc(DateTime local) => _zona.AUtc(local);
}
