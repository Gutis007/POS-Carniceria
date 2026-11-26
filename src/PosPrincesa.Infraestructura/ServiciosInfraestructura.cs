using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Infraestructura.Datos;

namespace PosPrincesa.Infraestructura;

public static class ServiciosInfraestructura
{
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection servicios, RutasDatos? rutas = null)
    {
        rutas ??= RutasDatos.Predeterminadas;

        servicios.AddSingleton(rutas);
        servicios.AddSingleton<IReloj, RelojSistema>();
        servicios.AddDbContext<PosDbContext>(opciones => ConfigurarSqlite(opciones, rutas.CadenaConexion));

        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoEf>();
        servicios.AddScoped<IAlmacenBitacora, AlmacenBitacoraEf>();
        servicios.AddScoped<IGeneradorFolios, GeneradorFoliosEf>();
        servicios.AddScoped<IRepositorioCuentas, RepositorioCuentasEf>();
        servicios.AddScoped<IRepositorioPedidos, RepositorioPedidosEf>();
        servicios.AddScoped<IRepositorioGastos, RepositorioGastosEf>();
        servicios.AddScoped<IConsultasReportes, ConsultasReportesEf>();
        servicios.AddSingleton<IExportador, Exportacion.Exportador>();
        servicios.AddScoped<IRepositorioUsuarios, RepositorioUsuariosEf>();
        servicios.AddScoped<IRepositorioTurnos, RepositorioTurnosEf>();
        servicios.AddScoped<IRepositorioConfiguracion, RepositorioConfiguracionEf>();
        servicios.AddScoped<IPlantillaCatalogo, PlantillaCatalogoEf>();
        servicios.AddScoped<IRepositorioCatalogo, RepositorioCatalogoEf>();
        servicios.AddScoped<IRepositorioVentas, RepositorioVentasEf>();
        servicios.AddScoped<IRepositorioClientes, RepositorioClientesEf>();
        // D-111: báscula por puerto serie, con el puerto elegido en Ajustes; sin puerto, la cantidad se escribe.
        servicios.AddSingleton<Peso.IPuertoSerial, Peso.PuertoSerialWindows>();
        servicios.AddScoped<IFuentePeso, Peso.FuentePesoSerial>();
        // D-84: ESC/POS por la cola de impresión de Windows, con la impresora elegida en Ajustes (D-77).
        servicios.AddSingleton<Impresion.IColaImpresion, Impresion.ColaImpresionWindows>();
        servicios.AddScoped<IImpresoraTickets, Impresion.ImpresoraEscPos>();
        servicios.AddSingleton<IAlmacenRespaldos, Respaldo.AlmacenRespaldosSqlite>();
        servicios.AddScoped<InicializadorBaseDatos>();
        return servicios;
    }

    public static DbContextOptionsBuilder ConfigurarSqlite(DbContextOptionsBuilder opciones, string cadenaConexion) =>
        opciones.UseSqlite(cadenaConexion).AddInterceptors(new PragmasSqlite());
}

/// <summary>Solo para <c>dotnet ef migrations add</c>: no abre ninguna base real.</summary>
public sealed class PosDbContextFabricaDiseno : IDesignTimeDbContextFactory<PosDbContext>
{
    public PosDbContext CreateDbContext(string[] args)
    {
        var opciones = new DbContextOptionsBuilder<PosDbContext>();
        ServiciosInfraestructura.ConfigurarSqlite(opciones, "Data Source=diseno.db");
        return new PosDbContext(opciones.Options);
    }
}
