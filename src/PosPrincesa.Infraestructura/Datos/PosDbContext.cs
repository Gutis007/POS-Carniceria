using Microsoft.EntityFrameworkCore;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Datos;

public sealed class PosDbContext(DbContextOptions<PosDbContext> opciones) : DbContext(opciones)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<TurnoCaja> TurnosCaja => Set<TurnoCaja>();

    public DbSet<MovimientoEfectivo> MovimientosEfectivo => Set<MovimientoEfectivo>();

    public DbSet<Categoria> Categorias => Set<Categoria>();

    public DbSet<Producto> Productos => Set<Producto>();

    public DbSet<HistorialPrecio> HistorialPrecios => Set<HistorialPrecio>();

    public DbSet<TipoCliente> TiposCliente => Set<TipoCliente>();

    public DbSet<PrecioLista> PreciosLista => Set<PrecioLista>();

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<PrecioEspecial> PreciosEspeciales => Set<PrecioEspecial>();

    public DbSet<Venta> Ventas => Set<Venta>();

    public DbSet<CuentaPorCobrar> CuentasPorCobrar => Set<CuentaPorCobrar>();

    public DbSet<Abono> Abonos => Set<Abono>();

    public DbSet<Pedido> Pedidos => Set<Pedido>();

    public DbSet<CategoriaGasto> CategoriasGasto => Set<CategoriaGasto>();

    public DbSet<Gasto> Gastos => Set<Gasto>();

    public DbSet<GastoRecurrente> GastosRecurrentes => Set<GastoRecurrente>();

    public DbSet<Bitacora> Bitacora => Set<Bitacora>();

    public DbSet<Configuracion> Configuracion => Set<Configuracion>();

    public DbSet<ContadorFolio> ContadoresFolio => Set<ContadorFolio>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ProtegerBitacora();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ProtegerBitacora();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<Dinero>().HaveConversion<DineroACentavos>();
        configuracion.Properties<Porcentaje>().HaveConversion<PorcentajeACentesimas>();
        configuracion.Properties<DateTime>().HaveConversion<FechaUtc>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.ApplyConfigurationsFromAssembly(typeof(PosDbContext).Assembly);

        // Nada se borra en cascada salvo los renglones de una venta o pedido en captura.
        foreach (var llave in modelo.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            if (!llave.IsOwnership && llave.DeleteBehavior == DeleteBehavior.Cascade && !EsRenglonDeSuDocumento(llave))
            {
                llave.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }
    }

    // Solo la llave renglón → venta/pedido; la llave renglón → producto queda en Restrict.
    private static bool EsRenglonDeSuDocumento(Microsoft.EntityFrameworkCore.Metadata.IMutableForeignKey llave) =>
        (llave.DeclaringEntityType.ClrType == typeof(RenglonVenta) && llave.PrincipalEntityType.ClrType == typeof(Venta)) ||
        (llave.DeclaringEntityType.ClrType == typeof(RenglonPedido) && llave.PrincipalEntityType.ClrType == typeof(Pedido));

    // D-19 y RNF-25: la bitácora solo acepta registros nuevos.
    private void ProtegerBitacora()
    {
        var alterados = ChangeTracker.Entries<Bitacora>()
            .Any(e => e.State is EntityState.Modified or EntityState.Deleted);

        if (alterados)
        {
            throw new InvalidOperationException("La bitácora es de solo agregar: no se puede editar ni borrar.");
        }
    }
}
