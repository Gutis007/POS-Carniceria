using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PosPrincesa.Dominio.Valores;
using PosPrincesa.Infraestructura.Datos;

namespace PosPrincesa.Infraestructura.Tests;

public sealed class MigracionesTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:;Foreign Keys=True");

    public MigracionesTests() => _conexion.Open();

    public void Dispose() => _conexion.Dispose();

    private PosDbContext NuevoContexto() => new(new DbContextOptionsBuilder<PosDbContext>().UseSqlite(_conexion).Options);

    [Fact]
    public async Task D43_BaseExistente_RecibeLosMontosRapidosDelPrototipo()
    {
        // Una base creada con la primera migración, con su fila de configuración.
        await using (var contexto = NuevoContexto())
        {
            await contexto.GetService<IMigrator>().MigrateAsync("20261122065423_Inicial");
            await contexto.Database.ExecuteSqlRawAsync(
                "INSERT INTO Configuracion (NombreNegocio, LimiteDescuento, UmbralPorVencerDias, MaximoKgPorRenglon) " +
                "VALUES ('Carnicería Princesa', 1000, 3, 100000)");
            await contexto.Database.ExecuteSqlRawAsync(
                "INSERT INTO TiposCliente (Nombre, ModoPrecio, Porcentaje) VALUES ('Mostrador', 0, 0), ('Taquería', 0, 0)");
        }

        await using (var contexto = NuevoContexto())
        {
            await contexto.Database.MigrateAsync();
        }

        await using var leer = NuevoContexto();
        var configuracion = await leer.Configuracion.SingleAsync();
        Assert.Equal([Dinero.Pesos(500m), Dinero.Pesos(1000m), Dinero.Pesos(1500m)], configuracion.MontosRapidos);
        Assert.False(configuracion.PlantillaUsada);
        Assert.Equal((await leer.TiposCliente.SingleAsync(t => t.Nombre == "Mostrador")).Id, configuracion.TipoClientePredeterminadoId); // D-51
    }

    [Fact]
    public async Task D61_AbonosExistentes_RecibenFolioA_YElContadorSigue()
    {
        await using (var contexto = NuevoContexto())
        {
            await contexto.GetService<IMigrator>().MigrateAsync("20261122162907_BajaDeClientes");
            await contexto.Database.ExecuteSqlRawAsync(
                "INSERT INTO TiposCliente (Nombre, ModoPrecio, Porcentaje) VALUES ('Taquería', 0, 0);" +
                "INSERT INTO Usuarios (Nombre, Rol, HashPin, Activo) VALUES ('Ana', 1, 'x', 1);" +
                "INSERT INTO Clientes (Nombre, TipoClienteId, LimiteCredito, PlazoDias, Activo, SaldoAFavor) VALUES ('Don Beto', 1, 0, 0, 1, 0);" +
                "INSERT INTO ContadoresFolio (Serie, Ultimo) VALUES (0, 0), (1, 0);" +
                "INSERT INTO Abonos (ClienteId, Monto, FormaPago, UsuarioId, FechaUtc, SaldoAFavorGenerado) VALUES " +
                "(1, 50000, 0, 1, '2026-10-17 17:00:00', 0), (1, 100000, 0, 1, '2026-10-30 17:00:00', 0);");
        }

        await using (var contexto = NuevoContexto())
        {
            await contexto.Database.MigrateAsync();
        }

        await using var leer = NuevoContexto();
        var folios = await leer.Abonos.OrderBy(a => a.Id).Select(a => a.Folio).ToListAsync();
        Assert.Equal(["A-0001", "A-0002"], folios.Select(f => f.ToString()));
        var contador = await leer.ContadoresFolio.SingleAsync(c => c.Serie == PosPrincesa.Dominio.Enumeraciones.SerieFolio.Abono);
        Assert.Equal("A-0003", contador.Siguiente().ToString());
    }
}
