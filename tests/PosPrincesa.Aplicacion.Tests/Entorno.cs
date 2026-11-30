using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Infraestructura.Datos;
using PosPrincesa.Infraestructura.Datos.Semilla;

namespace PosPrincesa.Aplicacion.Tests;

/// <summary>
/// Servicios de Aplicación sobre SQLite en memoria con la migración real y la semilla base
/// (CLAUDE.md, sección 11: sin mocks del DbContext). Cada <see cref="NuevaOperacion"/> usa un
/// DbContext nuevo, como hace la App con un alcance por operación (D-27).
/// </summary>
public sealed class Entorno : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:;Foreign Keys=True");

    public Entorno()
    {
        _conexion.Open();
        using var contexto = NuevoContexto();
        contexto.Database.Migrate();
        SemillaBase.AplicarAsync(contexto).GetAwaiter().GetResult();
    }

    public RelojFalso Reloj { get; } = new(new DateTime(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc)); // 08:00 en Colima

    public SesionEnMemoria Sesion { get; } = new();

    public CapturaVenta Captura { get; } = new();

    public ImpresoraDePrueba Impresora { get; } = new();

    public AlmacenRespaldosDePrueba Respaldos { get; } = new();

    public PosDbContext NuevoContexto() => new(new DbContextOptionsBuilder<PosDbContext>().UseSqlite(_conexion).Options);

    public Operacion NuevaOperacion() => new(NuevoContexto(), Reloj, Sesion, Captura, Impresora, Respaldos, Bascula);

    /// <summary>D-111: báscula falsa; las pruebas le ponen el peso o el problema.</summary>
    public BasculaDePrueba Bascula { get; } = new();

    public void Dispose() => _conexion.Dispose();
}

/// <summary>Los servicios de una operación, todos sobre el mismo DbContext.</summary>
public sealed class Operacion : IDisposable
{
    public Operacion(PosDbContext contexto, IReloj reloj, SesionEnMemoria sesion, CapturaVenta captura, IImpresoraTickets impresora, IAlmacenRespaldos respaldos, IFuentePeso bascula)
    {
        Contexto = contexto;
        var usuarios = new RepositorioUsuariosEf(contexto);
        var turnos = new RepositorioTurnosEf(contexto);
        var unidad = new UnidadDeTrabajoEf(contexto);
        var bitacora = new BitacoraService(new AlmacenBitacoraEf(contexto), reloj, sesion);

        Usuarios = new UsuarioService(usuarios, turnos, new RepositorioConfiguracionEf(contexto), unidad, bitacora, sesion, reloj);
        Caja = new CajaService(turnos, usuarios, new RepositorioConfiguracionEf(contexto), unidad, bitacora, sesion, reloj);
        Catalogo = new CatalogoService(new RepositorioCatalogoEf(contexto), new PlantillaCatalogoEf(contexto), unidad, bitacora, sesion, reloj);
        Autorizacion = new AutorizacionService(usuarios, unidad, bitacora);
        Ventas = new VentaService(
            captura, new RepositorioVentasEf(contexto), new RepositorioPedidosEf(contexto), new RepositorioClientesEf(contexto), new RepositorioCatalogoEf(contexto),
            turnos, usuarios, new RepositorioConfiguracionEf(contexto), new GeneradorFoliosEf(contexto), impresora, unidad, bitacora, sesion, reloj);
        Clientes = new ClienteService(
            new RepositorioClientesEf(contexto), new RepositorioCuentasEf(contexto), new RepositorioCatalogoEf(contexto), usuarios,
            new RepositorioConfiguracionEf(contexto), unidad, bitacora, sesion, reloj);
        Pedidos = new PedidoService(
            new RepositorioPedidosEf(contexto), new RepositorioClientesEf(contexto), new RepositorioCatalogoEf(contexto),
            new RepositorioConfiguracionEf(contexto), new GeneradorFoliosEf(contexto), unidad, bitacora, sesion, reloj);
        Gastos = new GastoService(new RepositorioGastosEf(contexto), turnos, usuarios, unidad, bitacora, sesion, reloj);
        Cuentas = new CuentasService(
            new RepositorioClientesEf(contexto), new RepositorioCuentasEf(contexto), new RepositorioCatalogoEf(contexto), turnos,
            new RepositorioConfiguracionEf(contexto), new GeneradorFoliosEf(contexto), new PosPrincesa.Infraestructura.Exportacion.Exportador(), unidad, bitacora, sesion, reloj);
        Reportes = new ReportesService(
            new ConsultasReportesEf(contexto), new RepositorioGastosEf(contexto), new RepositorioCuentasEf(contexto), new RepositorioClientesEf(contexto),
            new RepositorioCatalogoEf(contexto), new RepositorioConfiguracionEf(contexto), new PosPrincesa.Infraestructura.Exportacion.Exportador(), impresora, sesion, reloj);
        Respaldo = new RespaldoService(respaldos, new RepositorioConfiguracionEf(contexto), usuarios, unidad, bitacora, sesion, reloj);
        Ajustes = new AjustesService(new RepositorioConfiguracionEf(contexto), impresora, unidad, Usuarios, Respaldo, bitacora, sesion, reloj);
        Bascula = new BasculaService(bascula, new RepositorioConfiguracionEf(contexto), unidad, bitacora, sesion);
        Bitacora = new ConsultaBitacoraService(new AlmacenBitacoraEf(contexto), usuarios, new PosPrincesa.Infraestructura.Exportacion.Exportador(), sesion, reloj);
    }

    public RespaldoService Respaldo { get; }

    public BasculaService Bascula { get; }

    public AjustesService Ajustes { get; }

    public ConsultaBitacoraService Bitacora { get; }

    public ReportesService Reportes { get; }

    public AutorizacionService Autorizacion { get; }

    public ClienteService Clientes { get; }

    public PedidoService Pedidos { get; }

    public GastoService Gastos { get; }

    public CuentasService Cuentas { get; }

    public VentaService Ventas { get; }

    public PosDbContext Contexto { get; }

    public UsuarioService Usuarios { get; }

    public CajaService Caja { get; }

    public CatalogoService Catalogo { get; }

    public void Dispose() => Contexto.Dispose();
}

/// <summary>D-111: doble de prueba de la báscula (no del DbContext).</summary>
public sealed class BasculaDePrueba : IFuentePeso
{
    public LecturaPeso Lectura { get; set; } = LecturaPeso.SinBascula;

    public (string Puerto, int Baudios, string? Comando)? UltimaPrueba { get; private set; }

    public Task<LecturaPeso> LeerAsync(CancellationToken cancelacion = default) => Task.FromResult(Lectura);

    public Task<LecturaPeso> ProbarAsync(string puerto, int baudios, string? comando, CancellationToken cancelacion = default)
    {
        UltimaPrueba = (puerto, baudios, comando);
        return Task.FromResult(Lectura);
    }

    public IReadOnlyList<string> PuertosDisponibles() => ["COM1", "COM3"];
}

/// <summary>Doble de prueba del puerto de impresión (no del DbContext): imprime o falla a voluntad.</summary>
public sealed class ImpresoraDePrueba : IImpresoraTickets
{
    public bool Falla { get; set; }

    public List<Ticket> Impresos { get; } = [];

    public Task<PosPrincesa.Dominio.Errores.Resultado> ImprimirAsync(Ticket ticket, CancellationToken cancelacion = default)
    {
        if (Falla)
        {
            return Task.FromResult(PosPrincesa.Dominio.Errores.Resultado.Falla("impresora.sin-papel", "La impresora no tiene papel."));
        }

        Impresos.Add(ticket);
        return Task.FromResult(PosPrincesa.Dominio.Errores.Resultado.Exito());
    }

    public List<IReadOnlyList<string>> Textos { get; } = [];

    public Task<IReadOnlyList<string>> ImpresorasInstaladasAsync(CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<string>>(["POS-80", "Microsoft Print to PDF"]);

    public Task<PosPrincesa.Dominio.Errores.Resultado> ImprimirTextoAsync(IReadOnlyList<string> lineas, CancellationToken cancelacion = default)
    {
        Textos.Add(lineas);
        return Task.FromResult(Falla
            ? PosPrincesa.Dominio.Errores.Resultado.Falla("impresora.sin-papel", "La impresora no tiene papel.")
            : PosPrincesa.Dominio.Errores.Resultado.Exito());
    }
}

public sealed class RelojFalso(DateTime ahoraUtc) : IReloj
{
    public DateTime AhoraUtc { get; set; } = ahoraUtc;

    // Hora del centro de México, sin horario de verano.
    public DateTime ALocal(DateTime utc) => DateTime.SpecifyKind(utc.AddHours(-6), DateTimeKind.Unspecified);

    public DateTime AUtc(DateTime local) => DateTime.SpecifyKind(local.AddHours(6), DateTimeKind.Utc);
}

/// <summary>Doble del puerto de respaldos: guarda los "archivos" en memoria (el almacén real se prueba en Infraestructura).</summary>
public sealed class AlmacenRespaldosDePrueba : IAlmacenRespaldos
{
    public string CarpetaAutomaticos => @"C:\Datos\Respaldos";

    public string ArchivoDatos => @"C:\Datos\datos.db";

    public List<RespaldoInfo> Archivos { get; } = [];

    public List<string> Restaurados { get; } = [];

    public DateTime AhoraUtc { get; set; }

    public Task<PosPrincesa.Dominio.Errores.Resultado<RespaldoInfo>> RespaldarAsync(string carpeta, string nombreArchivo, CancellationToken cancelacion = default)
    {
        var info = new RespaldoInfo(Path.Combine(carpeta, nombreArchivo), AhoraUtc, 2_400_000);
        Archivos.Add(info);
        return Task.FromResult(PosPrincesa.Dominio.Errores.Resultado.Exito(info));
    }

    public Task<IReadOnlyList<RespaldoInfo>> AutomaticosAsync(CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<RespaldoInfo>>(Archivos.Where(a => a.Ruta.StartsWith(CarpetaAutomaticos, StringComparison.Ordinal)).OrderByDescending(a => a.FechaUtc).ToList());

    public Task<PosPrincesa.Dominio.Errores.Resultado<RespaldoInfo>> RevisarAsync(string archivo, CancellationToken cancelacion = default) =>
        Task.FromResult(Archivos.FirstOrDefault(a => a.Ruta == archivo) is { } info
            ? PosPrincesa.Dominio.Errores.Resultado.Exito(info)
            : PosPrincesa.Dominio.Errores.Resultado.Falla<RespaldoInfo>("respaldo.no-existe", "No encontré ese archivo."));

    public Task<PosPrincesa.Dominio.Errores.Resultado> RestaurarAsync(string archivo, CancellationToken cancelacion = default)
    {
        Restaurados.Add(archivo);
        return Task.FromResult(PosPrincesa.Dominio.Errores.Resultado.Exito());
    }
}
