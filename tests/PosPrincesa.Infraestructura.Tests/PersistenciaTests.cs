using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;
using PosPrincesa.Infraestructura.Datos;
using PosPrincesa.Infraestructura.Datos.Semilla;

namespace PosPrincesa.Infraestructura.Tests;

public sealed class PersistenciaTests : IDisposable
{
    private static readonly DateTime Ahora = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);

    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    private static Dinero P(decimal pesos) => Dinero.Pesos(pesos);

    private static Cantidad Kg(decimal kilos) => Cantidad.Crear(kilos, UnidadVenta.Kilo, 100m).Valor;

    private static Cantidad Pza(decimal piezas) => Cantidad.Crear(piezas, UnidadVenta.Pieza, 100m).Valor;

    /// <summary>Semilla base, un turno abierto del Dueño y los productos de la venta T-0123.</summary>
    private async Task<(int TurnoId, int UsuarioId, Dictionary<string, int> Productos)> PrepararAsync()
    {
        await using var contexto = _base.NuevoContexto();
        await SemillaBase.AplicarAsync(contexto);
        var dueno = await contexto.Usuarios.SingleAsync();

        var categoria = Categoria.Crear("Res", 1).Valor;
        contexto.Categorias.Add(categoria);
        await contexto.SaveChangesAsync();

        var productos = new (string, UnidadVenta, decimal)[]
        {
            ("Bistec", UnidadVenta.Kilo, 175m), ("Molida", UnidadVenta.Kilo, 120m), ("Chamorro", UnidadVenta.Kilo, 160m),
            ("Espinazo", UnidadVenta.Kilo, 95m), ("Pata", UnidadVenta.Kilo, 70m), ("Salchicha pavo 500 g", UnidadVenta.Pieza, 43m),
        }.Select(p => Producto.Crear(p.Item1, categoria.Id, p.Item2, P(p.Item3)).Valor).ToList();
        contexto.Productos.AddRange(productos);

        var turno = TurnoCaja.Abrir(dueno.Id, P(500m), Ahora).Valor;
        contexto.TurnosCaja.Add(turno);
        await contexto.SaveChangesAsync();

        return (turno.Id, dueno.Id, productos.ToDictionary(p => p.Nombre, p => p.Id));
    }

    private static async Task<Venta> CobrarVentaAsync(PosDbContext contexto, int turnoId, int usuarioId, int productoId, decimal precio)
    {
        var venta = Venta.Iniciar(turnoId, usuarioId, null, null, Ahora);
        venta.AgregarRenglon(productoId, "Bistec", Kg(1m), P(precio));
        var folio = await new GeneradorFoliosEf(contexto).SiguienteAsync(SerieFolio.Ticket);
        venta.Cobrar(folio, FormaPago.Tarjeta, null, null, Ahora);
        contexto.Ventas.Add(venta);
        return venta;
    }

    [Fact]
    public async Task VentaT0123_SeGuardaYSeLeeIgual()
    {
        var (turnoId, usuarioId, productos) = await PrepararAsync();

        await using (var contexto = _base.NuevoContexto())
        {
            var venta = Venta.Iniciar(turnoId, usuarioId, null, null, Ahora);
            venta.AgregarRenglon(productos["Bistec"], "Bistec", Kg(1.250m), P(175m));
            venta.AgregarRenglon(productos["Molida"], "Molida", Kg(0.500m), P(120m));
            venta.AgregarRenglon(productos["Chamorro"], "Chamorro", Kg(2m), P(160m));
            venta.AgregarRenglon(productos["Espinazo"], "Espinazo", Kg(1.5m), P(95m));
            venta.AgregarRenglon(productos["Pata"], "Pata", Kg(0.8m), P(70m));
            venta.AgregarRenglon(productos["Salchicha pavo 500 g"], "Salchicha pavo 500 g", Pza(2), P(43m));
            var folio = await new GeneradorFoliosEf(contexto).SiguienteAsync(SerieFolio.Ticket);
            Assert.True(venta.Cobrar(folio, FormaPago.Efectivo, P(1000m), null, Ahora).EsExito);
            contexto.Ventas.Add(venta);
            await new UnidadDeTrabajoEf(contexto).GuardarAsync();
        }

        await using (var contexto = _base.NuevoContexto())
        {
            var leida = await contexto.Ventas.Include(v => v.Renglones).SingleAsync();

            Assert.Equal("T-0001", leida.Folio.ToString());
            Assert.Equal(EstadoVenta.Cobrada, leida.Estado);
            Assert.Equal(6, leida.Renglones.Count);
            Assert.Equal(Kg(1.250m), leida.Renglones.Single(r => r.NombreProducto == "Bistec").Cantidad);
            Assert.Equal(Pza(2), leida.Renglones.Single(r => r.NombreProducto.StartsWith("Salchicha")).Cantidad);
            Assert.Equal(P(883.25m), leida.Total);
            Assert.Equal(P(116.75m), leida.Pago!.Cambio);
            Assert.Equal(DateTimeKind.Utc, leida.CobradaUtc!.Value.Kind);
            Assert.Equal(Ahora, leida.CobradaUtc);
        }

        // D-17: en la base son enteros (centavos y milésimas).
        using var comando = _base.Conexion.CreateCommand();
        comando.CommandText = "SELECT CantidadMilesimas, PrecioUnitario FROM RenglonesVenta WHERE NombreProducto = 'Bistec'";
        using var lector = comando.ExecuteReader();
        Assert.True(lector.Read());
        Assert.Equal(1250L, lector.GetInt64(0));
        Assert.Equal(17500L, lector.GetInt64(1));
    }

    [Fact]
    public async Task RN07_FoliosConsecutivosEntreVentas()
    {
        var (turnoId, usuarioId, productos) = await PrepararAsync();

        foreach (var esperado in new[] { "T-0001", "T-0002", "T-0003" })
        {
            await using var contexto = _base.NuevoContexto();
            var venta = await CobrarVentaAsync(contexto, turnoId, usuarioId, productos["Bistec"], 175m);
            await contexto.SaveChangesAsync();
            Assert.Equal(esperado, venta.Folio.ToString());
        }
    }

    [Fact]
    public async Task RN07_SiLaVentaNoSeGuarda_ElContadorNoAvanza()
    {
        var (turnoId, usuarioId, _) = await PrepararAsync();

        await using (var contexto = _base.NuevoContexto())
        {
            // Producto inexistente: la llave foránea hace fallar la transacción completa.
            await CobrarVentaAsync(contexto, turnoId, usuarioId, productoId: 9999, 175m);
            await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());
        }

        await using (var contexto = _base.NuevoContexto())
        {
            var contador = await contexto.ContadoresFolio.SingleAsync(c => c.Serie == SerieFolio.Ticket);
            Assert.Equal(0, contador.Ultimo);
        }
    }

    [Fact]
    public async Task RN07_FolioRepetido_LoRechazaLaBase()
    {
        var (turnoId, usuarioId, productos) = await PrepararAsync();
        await using var contexto = _base.NuevoContexto();

        foreach (var _ in new[] { 1, 2 })
        {
            var venta = Venta.Iniciar(turnoId, usuarioId, null, null, Ahora);
            venta.AgregarRenglon(productos["Bistec"], "Bistec", Kg(1m), P(175m));
            venta.Cobrar(new Folio(SerieFolio.Ticket, 50), FormaPago.Tarjeta, null, null, Ahora);
            contexto.Ventas.Add(venta);
        }

        await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());
    }

    [Fact]
    public async Task RNF25_Bitacora_NoSeEditaNiSeBorra()
    {
        await using (var contexto = _base.NuevoContexto())
        {
            var bitacora = new BitacoraService(new AlmacenBitacoraEf(contexto), new RelojFijo(Ahora), new SesionEnMemoria());
            bitacora.Registrar(AccionBitacora.Respaldo, "Respaldo manual a USB");
            await contexto.SaveChangesAsync();
        }

        await using (var contexto = _base.NuevoContexto())
        {
            var registro = await contexto.Bitacora.SingleAsync();
            contexto.Entry(registro).Property(r => r.Detalle).CurrentValue = "otro";
            Assert.Throws<InvalidOperationException>(() => contexto.SaveChanges());
        }

        await using (var contexto = _base.NuevoContexto())
        {
            contexto.Bitacora.Remove(await contexto.Bitacora.SingleAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => contexto.SaveChangesAsync());
        }

        // Ni con SQL directo: los triggers de la migración lo impiden.
        Assert.Throws<SqliteException>(() => Ejecutar("UPDATE Bitacora SET Detalle = 'x'"));
        Assert.Throws<SqliteException>(() => Ejecutar("DELETE FROM Bitacora"));
    }

    [Fact]
    public async Task ProductoConVentas_NoSeBorra_YCategoriaConProductos_Tampoco()
    {
        var (turnoId, usuarioId, productos) = await PrepararAsync();
        await using (var contexto = _base.NuevoContexto())
        {
            await CobrarVentaAsync(contexto, turnoId, usuarioId, productos["Bistec"], 175m);
            await contexto.SaveChangesAsync();
        }

        Assert.Throws<SqliteException>(() => Ejecutar($"DELETE FROM Productos WHERE Id = {productos["Bistec"]}"));
        Assert.Throws<SqliteException>(() => Ejecutar("DELETE FROM Categorias")); // RN-21
    }

    [Fact]
    public async Task RN18_AbonoConSaldoAFavor_SeGuardaYSeLeeIgual()
    {
        var (turnoId, usuarioId, productos) = await PrepararAsync();
        int clienteId;

        await using (var contexto = _base.NuevoContexto())
        {
            var tipo = await contexto.TiposCliente.FirstAsync(t => t.Nombre == "Taquería");
            var cliente = Cliente.Crear("Taquería Don Beto", tipo.Id).Valor;
            cliente.CambiarCredito(P(5000m), 7);
            contexto.Clientes.Add(cliente);
            await contexto.SaveChangesAsync();
            clienteId = cliente.Id;

            var venta = Venta.Iniciar(turnoId, usuarioId, cliente.Id, tipo.Id, Ahora);
            venta.AgregarRenglon(productos["Bistec"], "Bistec", Kg(2m), P(175m));
            venta.Cobrar(await new GeneradorFoliosEf(contexto).SiguienteAsync(SerieFolio.Ticket), FormaPago.Credito, null, cliente, Ahora);
            contexto.Ventas.Add(venta);
            await contexto.SaveChangesAsync();

            var cuenta = CuentaPorCobrar.Crear(venta, cliente, new DateOnly(2026, 11, 5));
            contexto.CuentasPorCobrar.Add(cuenta);
            contexto.Abonos.Add(Abono.Registrar(cliente, P(400m), FormaPago.Efectivo, usuarioId, turnoId, Ahora, [cuenta], new Folio(SerieFolio.Abono, 1)).Valor);
            await contexto.SaveChangesAsync();
        }

        await using (var contexto = _base.NuevoContexto())
        {
            var cuenta = await contexto.CuentasPorCobrar.SingleAsync();
            var cliente = await contexto.Clientes.SingleAsync(c => c.Id == clienteId);
            var abono = await contexto.Abonos.Include(a => a.Aplicaciones).ThenInclude(a => a.Cuenta).SingleAsync();

            Assert.True(cuenta.EstaSaldada);
            Assert.Equal("T-0001", cuenta.FolioVenta.ToString());
            Assert.Equal(new DateOnly(2026, 11, 12), cuenta.Vencimiento);
            Assert.Equal(P(50m), cliente.SaldoAFavor);
            Assert.Equal(P(350m), abono.Aplicaciones.Single().Monto);
            Assert.Equal(cuenta.Id, abono.Aplicaciones.Single().Cuenta.Id);
        }
    }

    [Fact]
    public async Task PedidoP0121_SeGuardaConFolioYPrecioFijado()
    {
        var (_, usuarioId, productos) = await PrepararAsync();

        await using (var contexto = _base.NuevoContexto())
        {
            var tipo = await contexto.TiposCliente.FirstAsync();
            var cliente = Cliente.Crear("Taquería Don Beto", tipo.Id).Valor;
            contexto.Clientes.Add(cliente);
            await contexto.SaveChangesAsync();

            var folio = await new GeneradorFoliosEf(contexto).SiguienteAsync(SerieFolio.Pedido);
            var pedido = Pedido.Crear(folio, cliente.Id, Ahora.AddDays(1), "7 am", usuarioId, Ahora);
            pedido.AgregarRenglon(productos["Bistec"], "Bistec", Kg(5m), P(175m));
            pedido.AgregarRenglon(productos["Molida"], "Molida", Kg(3m), P(120m));
            pedido.AgregarRenglon(productos["Chamorro"], "Chamorro", Kg(4m), P(160m));
            contexto.Pedidos.Add(pedido);
            await contexto.SaveChangesAsync();
        }

        await using (var contexto = _base.NuevoContexto())
        {
            var pedido = await contexto.Pedidos.Include(p => p.Renglones).SingleAsync();
            Assert.Equal("P-0001", pedido.Folio.ToString());
            Assert.Equal(P(1875m), pedido.Total);
        }
    }

    [Fact]
    public async Task VentaEnCaptura_QuitarRenglon_LoBorraDeLaBase()
    {
        var (turnoId, usuarioId, productos) = await PrepararAsync();
        await using var contexto = _base.NuevoContexto();
        var venta = Venta.Iniciar(turnoId, usuarioId, null, null, Ahora);
        venta.AgregarRenglon(productos["Bistec"], "Bistec", Kg(1m), P(175m));
        var molida = venta.AgregarRenglon(productos["Molida"], "Molida", Kg(1m), P(120m)).Valor;
        contexto.Ventas.Add(venta);
        await contexto.SaveChangesAsync();

        venta.QuitarRenglon(molida);
        await contexto.SaveChangesAsync();

        Assert.Equal(1, await contexto.Set<RenglonVenta>().CountAsync());
    }

    private void Ejecutar(string sql)
    {
        using var comando = _base.Conexion.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }
}
