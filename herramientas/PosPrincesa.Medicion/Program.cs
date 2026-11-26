// Paso 12 (CLAUDE.md, sección 13): genera una carpeta de datos con el volumen de varios años de operación
// para medir el arranque (RNF-03) y la respuesta (RNF-01) en el equipo de la carnicería.
//
//   dotnet run --project herramientas/PosPrincesa.Medicion -- <carpeta> [días=730] [ventas por día=80]
//
// Usuarios: Don Chuy (PIN 1234), Ana (1111) y Luis (2222). Ana queda con el turno de hoy abierto.
// Los datos son ficticios y se crean con las entidades del dominio, así que respetan sus reglas.
using System.Diagnostics;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;
using PosPrincesa.Infraestructura;
using PosPrincesa.Infraestructura.Datos;
using PosPrincesa.Infraestructura.Datos.Semilla;

if (args.Length < 1)
{
    Console.WriteLine("Uso: PosPrincesa.Medicion <carpeta> [días=730] [ventas por día=80]");
    return 1;
}

var rutas = new RutasDatos(args[0]);
var dias = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 730;
var ventasPorDia = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 80;
if (File.Exists(rutas.ArchivoDatos))
{
    Console.WriteLine($"Ya hay datos en {rutas.Carpeta}. Usa una carpeta nueva.");
    return 1;
}

var reloj = Stopwatch.StartNew();
Directory.CreateDirectory(rutas.Carpeta);

PosDbContext Contexto()
{
    var opciones = new DbContextOptionsBuilder<PosDbContext>();
    ServiciosInfraestructura.ConfigurarSqlite(opciones, rutas.CadenaConexion);
    return new PosDbContext(opciones.Options);
}

int duenoId, anaId, luisId;
List<(int Id, string Nombre, UnidadVenta Unidad, Dinero Precio)> productos = [];
List<int> clientes = [];
Dictionary<string, int> categoriasGasto;
int taqueria, mostrador;

using (var contexto = Contexto())
{
    contexto.Database.Migrate();
    await SemillaBase.AplicarAsync(contexto);
    var dueno = contexto.Usuarios.Single(u => u.Rol == Rol.Dueno);
    dueno.ConfigurarPrimerIngreso("Don Chuy", ProtectorPin.Proteger("1234"));
    var ana = Usuario.Crear("Ana", Rol.Cajero, ProtectorPin.Proteger("1111")).Valor;
    var luis = Usuario.Crear("Luis", Rol.Cajero, ProtectorPin.Proteger("2222")).Valor;
    contexto.Usuarios.AddRange(ana, luis);

    // Catálogo parecido al del prototipo: 5 categorías y 40 productos.
    var nombresCategoria = new[] { "Res", "Cerdo", "Pollo", "Salchichonería", "Empaquetados" };
    var categorias = nombresCategoria.Select((n, i) => Categoria.Crear(n, i + 1).Valor).ToList();
    contexto.Categorias.AddRange(categorias);
    contexto.SaveChanges();
    var azarCatalogo = new Random(12);
    for (var i = 0; i < 40; i++)
    {
        var categoria = categorias[i % categorias.Count];
        var pieza = categoria.Nombre is "Salchichonería" or "Empaquetados";
        var producto = Producto.Crear(
            $"{categoria.Nombre} {i + 1:00}", categoria.Id, pieza ? UnidadVenta.Pieza : UnidadVenta.Kilo,
            Dinero.Pesos(40m + (azarCatalogo.Next(40) * 5m)), favorito: i < 8).Valor;
        contexto.Productos.Add(producto);
    }

    taqueria = contexto.TiposCliente.Single(t => t.Nombre == "Taquería").Id;
    mostrador = contexto.TiposCliente.Single(t => t.Nombre == "Mostrador").Id;
    for (var i = 0; i < 25; i++)
    {
        var cliente = Cliente.Crear($"Cliente de negocio {i + 1:00}", taqueria, $"312 000 {i:0000}").Valor;
        cliente.CambiarCredito(Dinero.Pesos(8000m), 7);
        contexto.Clientes.Add(cliente);
    }

    contexto.SaveChanges();
    duenoId = dueno.Id;
    anaId = ana.Id;
    luisId = luis.Id;
    productos = contexto.Productos.Select(p => new { p.Id, p.Nombre, p.Unidad, p.PrecioNormal }).AsEnumerable()
        .Select(p => (p.Id, p.Nombre, p.Unidad, p.PrecioNormal)).ToList();
    clientes = contexto.Clientes.Select(c => c.Id).ToList();
    categoriasGasto = contexto.CategoriasGasto.ToDictionary(c => c.Nombre, c => c.Id);
}

var azar = new Random(7);
var hoyLocal = DateTime.UtcNow.AddHours(-6).Date;
var ventasTotales = 0;
for (var d = dias - 1; d >= 0; d--)
{
    using var contexto = Contexto();
    contexto.ChangeTracker.AutoDetectChangesEnabled = false;
    var contadorT = contexto.ContadoresFolio.Single(c => c.Serie == SerieFolio.Ticket);
    var contadorA = contexto.ContadoresFolio.Single(c => c.Serie == SerieFolio.Abono);
    var diaUtc = hoyLocal.AddDays(-d).AddHours(6); // 00:00 en Colima.
    foreach (var (cajero, inicio, fin, parte) in new[] { (anaId, 8, 14, 0), (luisId, 14, 20, 1) })
    {
        var aperturaUtc = diaUtc.AddHours(inicio);
        if (aperturaUtc > DateTime.UtcNow)
        {
            continue;
        }

        var turno = TurnoCaja.Abrir(cajero, Dinero.Pesos(500m), aperturaUtc).Valor;
        contexto.TurnosCaja.Add(turno);
        contexto.SaveChanges();
        var efectivo = 0m;
        var cuantas = (ventasPorDia / 2) + azar.Next(-5, 6);
        for (var v = 0; v < cuantas; v++)
        {
            var hora = aperturaUtc.AddMinutes(5 + (v * 340.0 / cuantas));
            if (hora > DateTime.UtcNow)
            {
                break;
            }

            Cliente? cliente = null;
            var aCredito = azar.Next(15) == 0;
            if (aCredito)
            {
                var elegido = clientes[azar.Next(clientes.Count)];
                cliente = contexto.Clientes.Single(c => c.Id == elegido);
            }

            var venta = Venta.Iniciar(turno.Id, cajero, cliente?.Id, cliente is null ? mostrador : taqueria, hora);
            for (var r = 0; r < 1 + azar.Next(4); r++)
            {
                var p = productos[azar.Next(productos.Count)];
                var cantidad = p.Unidad == UnidadVenta.Kilo ? Math.Round(0.25m + ((decimal)azar.NextDouble() * 2.5m), 3) : 1 + azar.Next(4);
                venta.AgregarRenglon(p.Id, p.Nombre, Cantidad.Crear(cantidad, p.Unidad, 100m).Valor, p.Precio);
            }

            var forma = aCredito ? FormaPago.Credito : (v % 6 == 5 ? FormaPago.Tarjeta : FormaPago.Efectivo);
            venta.Cobrar(contadorT.Siguiente(), forma, forma == FormaPago.Efectivo ? venta.Total : null, cliente, hora);
            contexto.Ventas.Add(venta);
            if (aCredito)
            {
                contexto.CuentasPorCobrar.Add(CuentaPorCobrar.Crear(venta, cliente!, DateOnly.FromDateTime(hora.AddHours(-6))));
            }

            if (forma == FormaPago.Efectivo)
            {
                efectivo += venta.Total.Valor;
            }

            ventasTotales++;
        }

        if (parte == 0 && aperturaUtc.AddMinutes(30) <= DateTime.UtcNow)
        {
            var hielo = 80m + (azar.Next(5) * 20m);
            contexto.Gastos.Add(Gasto.Registrar(categoriasGasto["Hielo y refrigeración"], Dinero.Pesos(hielo), FormaPago.Efectivo, cajero, turno.Id, aperturaUtc.AddMinutes(30), null, null, null).Valor);
            efectivo -= hielo;
            if (d % 3 == 0)
            {
                contexto.Gastos.Add(Gasto.Registrar(categoriasGasto["Compra de carne"], Dinero.Pesos(1800m + (azar.Next(4) * 200m)), FormaPago.Transferencia, duenoId, turno.Id, aperturaUtc.AddMinutes(35), "Ganadería El Mezquite", null, null).Valor);
            }
        }

        contexto.ChangeTracker.DetectChanges();
        contexto.SaveChanges();

        // Los sábados por la tarde cada cliente con saldo abona lo que debe.
        if (parte == 1 && diaUtc.DayOfWeek == DayOfWeek.Saturday && aperturaUtc.AddHours(5) <= DateTime.UtcNow)
        {
            contexto.ChangeTracker.AutoDetectChangesEnabled = true;
            foreach (var clienteId in clientes)
            {
                var cuentas = contexto.CuentasPorCobrar.Where(c => c.ClienteId == clienteId).ToList();
                var saldo = Dinero.Suma(cuentas.Select(c => c.Saldo));
                if (saldo.EsPositivo)
                {
                    var cliente = contexto.Clientes.Single(c => c.Id == clienteId);
                    contexto.Abonos.Add(Abono.Registrar(cliente, saldo, FormaPago.Efectivo, cajero, turno.Id, aperturaUtc.AddHours(5), cuentas, contadorA.Siguiente()).Valor);
                    efectivo += saldo.Valor;
                }
            }

            contexto.SaveChanges();
            contexto.ChangeTracker.AutoDetectChangesEnabled = false;
        }

        var cierreUtc = diaUtc.AddHours(fin);
        if (cierreUtc <= DateTime.UtcNow)
        {
            var esperado = 500m + efectivo;
            turno.Cerrar(Dinero.Pesos(esperado), Dinero.Pesos(esperado), null, cierreUtc);
            contexto.ChangeTracker.DetectChanges();
            contexto.SaveChanges();
        }
    }

    if (d % 60 == 0)
    {
        Console.WriteLine($"  … faltan {d} días ({ventasTotales:N0} ventas, {reloj.Elapsed:mm\\:ss})");
    }
}

using (var contexto = Contexto())
{
    // Hoy: Ana tiene el turno abierto (como en el prototipo); el de Luis no se abre.
    var abiertos = contexto.TurnosCaja.Where(t => t.CierreUtc == null).ToList();
    Console.WriteLine($"Listo: {ventasTotales:N0} ventas en {dias} días, {abiertos.Count} turno(s) abierto(s). {new FileInfo(rutas.ArchivoDatos).Length / 1024 / 1024} MB. Tardó {reloj.Elapsed:mm\\:ss}.");
}

return 0;
