using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;
using PosPrincesa.Infraestructura.Datos;
using PosPrincesa.Infraestructura.Impresion;
using PosPrincesa.Infraestructura.Respaldo;

namespace PosPrincesa.Infraestructura.Tests;

/// <summary>Respaldo y restauración sobre archivos reales (RF-65) y el formato ESC/POS del ticket (D-84).</summary>
public sealed class RespaldoEImpresionTests : IDisposable
{
    private static readonly DateTime Ahora = new(2026, 11, 4, 16, 55, 0, DateTimeKind.Utc);

    private readonly RutasDatos _rutas = new(Path.Combine(Path.GetTempPath(), "PosPrincesaPruebas", Guid.NewGuid().ToString("N")));

    private string Usb => Path.Combine(_rutas.Carpeta, "USB");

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

    private async Task<string> NombreNegocioAsync()
    {
        await using var contexto = NuevoContexto();
        return (await contexto.Configuracion.SingleAsync()).NombreNegocio;
    }

    private async Task CambiarNombreAsync(string nombre)
    {
        await using var contexto = NuevoContexto();
        (await contexto.Configuracion.SingleAsync()).NombreNegocio = nombre;
        await contexto.SaveChangesAsync();
    }

    [Fact]
    public async Task RF65_Respaldar_Revisar_YRestaurar_DevuelveLosDatosDelRespaldo()
    {
        await using (var contexto = NuevoContexto())
        {
            await new InicializadorBaseDatos(contexto, _rutas, new RelojFijo(Ahora)).PrepararAsync();
        }

        var almacen = new AlmacenRespaldosSqlite(_rutas);
        var hecho = await almacen.RespaldarAsync(Usb, "Respaldo_Princesa_2026-11-04_1055.db");
        Assert.True(hecho.EsExito, hecho.MensajeError);
        Assert.True(hecho.Valor.Bytes > 0);
        Assert.True((await almacen.RevisarAsync(hecho.Valor.Ruta)).EsExito);

        // Después del respaldo cambia algo; al restaurar regresa como estaba.
        await CambiarNombreAsync("Otro nombre");
        Assert.Equal("Otro nombre", await NombreNegocioAsync());
        var restaurado = await almacen.RestaurarAsync(hecho.Valor.Ruta);
        Assert.True(restaurado.EsExito, restaurado.MensajeError);
        Assert.Equal("Carnicería Princesa", await NombreNegocioAsync());

        Assert.Empty(await almacen.AutomaticosAsync()); // El de la USB no es automático.
        Assert.True((await almacen.RespaldarAsync(almacen.CarpetaAutomaticos, "Respaldo_Princesa_2026-11-04_0800.db")).EsExito);
        Assert.Single(await almacen.AutomaticosAsync());
    }

    [Fact]
    public async Task RF65_UnArchivoQueNoEsRespaldo_NoSeAcepta()
    {
        Directory.CreateDirectory(Usb);
        var texto = Path.Combine(Usb, "notas.db");
        await File.WriteAllTextAsync(texto, "no es una base de datos");
        var almacen = new AlmacenRespaldosSqlite(_rutas);
        Assert.True((await almacen.RevisarAsync(texto)).EsFalla);
        Assert.Equal("No encontré ese archivo. Revisa que la memoria esté conectada.", (await almacen.RevisarAsync(Path.Combine(Usb, "falta.db"))).MensajeError);

        var otraBase = Path.Combine(Usb, "otra.db");
        using (var conexion = new SqliteConnection($"Data Source={otraBase};Pooling=False"))
        {
            conexion.Open();
            using var crear = conexion.CreateCommand();
            crear.CommandText = "CREATE TABLE Recetas (Nombre TEXT);";
            crear.ExecuteNonQuery();
        }

        Assert.Equal("Ese archivo no es un respaldo de este punto de venta.", (await almacen.RevisarAsync(otraBase)).MensajeError);
    }

    private static Ticket TicketT0123() => new(
        "Carnicería Princesa",
        "Av. Juárez 10 · Tel. 312 000 0000",
        "¡Gracias por su compra!",
        new Folio(SerieFolio.Ticket, 123),
        new DateTime(2026, 11, 4, 10, 42, 0),
        "Ana",
        "Taquería Don Beto",
        [
            new TicketRenglon("Bistec", Cantidad.Crear(1.25m, UnidadVenta.Kilo, 100m).Valor, Dinero.Pesos(175m), Dinero.Pesos(218.75m)),
            new TicketRenglon("Salchicha pavo 500 g", Cantidad.Crear(2m, UnidadVenta.Pieza, 100m).Valor, Dinero.Pesos(43m), Dinero.Pesos(86m)),
        ],
        Dinero.Pesos(304.75m),
        Dinero.Cero,
        Dinero.Pesos(304.75m),
        "Efectivo",
        Dinero.Pesos(500m),
        Dinero.Pesos(195.25m));

    private static string[] Renglones(byte[] bytes)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(850).GetString(bytes).Split('\n');
    }

    [Theory]
    [InlineData(58, 32)]
    [InlineData(80, 48)]
    public void D84_Ticket_RespetaElAnchoDelPapel_ConAcentosEnPc850(int papel, int columnas)
    {
        var bytes = TicketEscPos.Ticket(TicketT0123(), papel);
        var renglones = Renglones(bytes);

        Assert.Equal([0x1B, (byte)'@', 0x1B, (byte)'t', 2], bytes[..5]); // Reinicia y elige PC850.
        Assert.Equal([0x1D, (byte)'V', 66, 0], bytes[^4..]);              // Corta el papel al final.
        Assert.Contains(renglones, r => r.EndsWith(new string('-', columnas), StringComparison.Ordinal));
        Assert.Contains(renglones, r => r.StartsWith("Atendió: Ana", StringComparison.Ordinal));
        Assert.Contains(renglones, r => r.Contains("¡Gracias por su compra!", StringComparison.Ordinal));

        var bistec = Assert.Single(renglones, r => r.Contains("1.250 kg x $175.00", StringComparison.Ordinal));
        Assert.Equal(columnas, bistec.Length);
        Assert.EndsWith("$218.75", bistec, StringComparison.Ordinal);
        Assert.Contains(renglones, r => r.StartsWith("  2 pza x $43.00", StringComparison.Ordinal));
        Assert.Contains(renglones, r => r.StartsWith("Cambio", StringComparison.Ordinal) && r.EndsWith("$195.25", StringComparison.Ordinal));
    }

    [Fact]
    public void D90_CajonDeDinero_SoloCuandoElTicketLoPide()
    {
        byte[] pulso = [0x1B, (byte)'p', 0, 25, 250];
        var conCajon = TicketEscPos.Ticket(TicketT0123() with { AbrirCajon = true }, 80);
        var sinCajon = TicketEscPos.Ticket(TicketT0123(), 80);

        Assert.Equal(pulso, conCajon[5..10]); // Justo después de reiniciar y elegir PC850.
        Assert.Equal(-1, sinCajon.AsSpan().IndexOf(pulso));
    }

    [Fact]
    public void D84_TextoLargo_SePartePorPalabras()
    {
        var renglones = TicketEscPos.Partir("Carnicería Princesa · Av. Juárez 10 · Colima, Colima", 32);
        Assert.All(renglones, r => Assert.True(r.Length <= 32));
        Assert.Equal("Carnicería Princesa · Av. Juárez", renglones[0]);
        Assert.Equal("10 · Colima, Colima", renglones[1]);
    }

    [Fact]
    public void D115_Acomodo_CambiaOrdenDatosYTamano_DelTicket()
    {
        var diseno = DisenoTicket.Predeterminado.Mover(SeccionTicket.Pie, -1).Mover(SeccionTicket.Pie, -1) with
        {
            MostrarCajero = false,
            MostrarCliente = false,
            MostrarPrecioUnitario = false,
            TotalGrande = false,
            AlineacionPie = AlineacionTicket.Izquierda,
        };
        var bytes = TicketEscPos.Ticket(TicketT0123(), 58, diseno);
        var renglones = Renglones(bytes);

        Assert.DoesNotContain(renglones, r => r.Contains("Atendió", StringComparison.Ordinal));
        Assert.DoesNotContain(renglones, r => r.Contains("Taquería Don Beto", StringComparison.Ordinal));
        Assert.DoesNotContain(renglones, r => r.Contains(" x $175.00", StringComparison.Ordinal));
        var bistec = Assert.Single(renglones, r => r.Contains("Bistec", StringComparison.Ordinal));
        Assert.EndsWith("$218.75", bistec, StringComparison.Ordinal); // Producto e importe en un renglón.

        var pie = Array.FindIndex(renglones, r => r.Contains("¡Gracias por su compra!", StringComparison.Ordinal));
        var productos = Array.FindIndex(renglones, r => r.Contains("Bistec", StringComparison.Ordinal));
        var total = Array.FindIndex(renglones, r => r.Contains("TOTAL", StringComparison.Ordinal));
        Assert.True(pie < productos && productos < total);

        byte[] altoDoble = [0x1D, (byte)'!', 0x01];
        Assert.Equal(-1, bytes.AsSpan().IndexOf(altoDoble)); // TOTAL normal.
        Assert.NotEqual(-1, TicketEscPos.Ticket(TicketT0123(), 58).AsSpan().IndexOf(altoDoble));
    }

    [Fact]
    public void D115_NombreGrande_SeParteALaMitadDeColumnas()
    {
        var ticket = TicketT0123() with { NombreNegocio = "Carnicería Princesa de Colima" };
        var renglones = Renglones(TicketEscPos.Ticket(ticket, 58));
        Assert.Contains(renglones, r => r.EndsWith("Carnicería", StringComparison.Ordinal));
        Assert.Contains(renglones, r => r.EndsWith("Princesa de", StringComparison.Ordinal));
    }

    [Fact]
    public void D115_Acomodo_SeGuardaComoJson_YUnTextoDanadoUsaElPredeterminado()
    {
        var diseno = DisenoTicket.Predeterminado.Mover(SeccionTicket.Productos, -1) with
        {
            MostrarPago = false,
            AlineacionEncabezado = AlineacionTicket.Izquierda,
        };

        Assert.Equal(diseno, DisenoTicketAJson.DeJson(DisenoTicketAJson.AJson(diseno)));
        Assert.Equal(DisenoTicket.Predeterminado, DisenoTicketAJson.DeJson("no es json"));
        Assert.Equal(DisenoTicket.Predeterminado, DisenoTicketAJson.DeJson(
            DisenoTicketAJson.AJson(DisenoTicket.Predeterminado).Replace("\"Pie\"", "\"Encabezado\"", StringComparison.Ordinal)));
    }
}
