using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Infraestructura.Datos;

namespace PosPrincesa.Infraestructura.Tests;

/// <summary>Arranque sobre un archivo real en una carpeta temporal.</summary>
public sealed class ArranqueTests : IDisposable
{
    private static readonly DateTime Ahora = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);

    private readonly RutasDatos _rutas = new(Path.Combine(Path.GetTempPath(), "PosPrincesaPruebas", Guid.NewGuid().ToString("N")));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_rutas.Carpeta))
        {
            Directory.Delete(_rutas.Carpeta, recursive: true);
        }
    }

    private PosDbContext NuevoContexto()
    {
        var opciones = new DbContextOptionsBuilder<PosDbContext>();
        ServiciosInfraestructura.ConfigurarSqlite(opciones, _rutas.CadenaConexion);
        return new PosDbContext(opciones.Options);
    }

    private Task<string?> PrepararAsync()
    {
        using var contexto = NuevoContexto();
        return new InicializadorBaseDatos(contexto, _rutas, new RelojFijo(Ahora)).PrepararAsync();
    }

    [Fact]
    public async Task PrimerArranque_CreaLaBaseConSemilla_SinRespaldo()
    {
        Assert.Null(await PrepararAsync());

        Assert.True(File.Exists(_rutas.ArchivoDatos));
        await using var contexto = NuevoContexto();
        Assert.Equal(1, await contexto.Usuarios.CountAsync());

        // Un segundo arranque sin migraciones nuevas no respalda ni duplica la semilla.
        Assert.Null(await PrepararAsync());
        Assert.Equal(1, await contexto.Usuarios.CountAsync());
    }

    [Fact]
    public async Task RNF26_ConDatosYMigracionPendiente_RespaldaAntesDeMigrar()
    {
        Directory.CreateDirectory(_rutas.Carpeta);
        using (var previa = new SqliteConnection($"Data Source={_rutas.ArchivoDatos};Pooling=False"))
        {
            previa.Open();
            using var crear = previa.CreateCommand();
            crear.CommandText = "CREATE TABLE DatosAnteriores (Valor TEXT); INSERT INTO DatosAnteriores VALUES ('venta de ayer');";
            crear.ExecuteNonQuery();
        }

        var respaldo = await PrepararAsync();

        Assert.NotNull(respaldo);
        Assert.StartsWith(_rutas.CarpetaRespaldos, respaldo);
        using var copia = new SqliteConnection($"Data Source={respaldo};Mode=ReadOnly;Pooling=False");
        copia.Open();
        using var leer = copia.CreateCommand();
        leer.CommandText = "SELECT Valor FROM DatosAnteriores";
        Assert.Equal("venta de ayer", leer.ExecuteScalar());
    }

    [Fact]
    public async Task D18_LaBaseQuedaEnModoWal()
    {
        await PrepararAsync();
        await using var contexto = NuevoContexto();
        await contexto.Database.OpenConnectionAsync();
        await using var comando = contexto.Database.GetDbConnection().CreateCommand();

        comando.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", (string?)await comando.ExecuteScalarAsync());

        comando.CommandText = "PRAGMA synchronous";
        Assert.Equal(2L, (long?)await comando.ExecuteScalarAsync()); // 2 = FULL
    }

    [Fact]
    public void RelojSistema_ConvierteAHoraDelCentroDeMexico()
    {
        var reloj = new RelojSistema();
        var utc = new DateTime(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);

        Assert.Equal(new DateTime(2026, 11, 5, 12, 0, 0), reloj.ALocal(utc));
        Assert.Equal(utc, reloj.AUtc(new DateTime(2026, 11, 5, 12, 0, 0)));
    }
}
