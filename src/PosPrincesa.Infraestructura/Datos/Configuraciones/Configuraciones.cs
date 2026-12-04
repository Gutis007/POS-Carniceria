using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Datos.Configuraciones;

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("Usuarios");
        b.Property(u => u.Nombre).HasMaxLength(80);
        b.HasIndex(u => u.Nombre).IsUnique();
        b.Ignore(u => u.TienePin);
    }
}

internal sealed class TurnoCajaConfiguracion : IEntityTypeConfiguration<TurnoCaja>
{
    public void Configure(EntityTypeBuilder<TurnoCaja> b)
    {
        b.ToTable("TurnosCaja");
        b.HasOne<Usuario>().WithMany().HasForeignKey(t => t.UsuarioId);
        b.Ignore(t => t.EstaAbierto);
        b.Property(t => t.Motivo).HasMaxLength(500);
    }
}

internal sealed class MovimientoEfectivoConfiguracion : IEntityTypeConfiguration<MovimientoEfectivo>
{
    public void Configure(EntityTypeBuilder<MovimientoEfectivo> b)
    {
        b.ToTable("MovimientosEfectivo");
        b.HasOne<TurnoCaja>().WithMany().HasForeignKey(m => m.TurnoId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(m => m.UsuarioId);
        b.Property(m => m.Motivo).HasMaxLength(500);
    }
}

internal sealed class CategoriaConfiguracion : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> b)
    {
        b.ToTable("Categorias");
        b.Property(c => c.Nombre).HasMaxLength(80);
        b.HasIndex(c => c.Nombre).IsUnique();
    }
}

internal sealed class ProductoConfiguracion : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> b)
    {
        b.ToTable("Productos");
        b.Property(p => p.Nombre).HasMaxLength(120);
        b.HasIndex(p => p.Nombre).IsUnique();

        // D-100: un código por producto y ninguno repetido (SQLite permite varios NULL en un índice único).
        b.Property(p => p.CodigoBarras).HasMaxLength(48);
        b.HasIndex(p => p.CodigoBarras).IsUnique();

        // RN-21: una sola categoría; Restrict impide borrar una categoría con productos.
        b.HasOne<Categoria>().WithMany().HasForeignKey(p => p.CategoriaId);
        b.Ignore(p => p.TienePrecio);
    }
}

internal sealed class HistorialPrecioConfiguracion : IEntityTypeConfiguration<HistorialPrecio>
{
    public void Configure(EntityTypeBuilder<HistorialPrecio> b)
    {
        b.ToTable("HistorialPrecios");
        b.HasOne(h => h.Producto).WithMany().HasForeignKey("ProductoId");
        b.Ignore(h => h.EsAlta);
        b.HasOne<Usuario>().WithMany().HasForeignKey(h => h.UsuarioId);
    }
}

internal sealed class TipoClienteConfiguracion : IEntityTypeConfiguration<TipoCliente>
{
    public void Configure(EntityTypeBuilder<TipoCliente> b)
    {
        b.ToTable("TiposCliente");
        b.Property(t => t.Nombre).HasMaxLength(80);
        b.HasIndex(t => t.Nombre).IsUnique();
    }
}

internal sealed class PrecioListaConfiguracion : IEntityTypeConfiguration<PrecioLista>
{
    public void Configure(EntityTypeBuilder<PrecioLista> b)
    {
        b.ToTable("PreciosLista");
        b.HasOne<TipoCliente>().WithMany().HasForeignKey(p => p.TipoClienteId);
        b.HasOne<Producto>().WithMany().HasForeignKey(p => p.ProductoId);
        b.HasIndex(p => new { p.TipoClienteId, p.ProductoId }).IsUnique();
    }
}

internal sealed class ClienteConfiguracion : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.ToTable("Clientes");
        b.Property(c => c.Nombre).HasMaxLength(120);
        b.Property(c => c.Telefono).HasMaxLength(30);
        b.Property(c => c.Nota).HasMaxLength(500);
        b.Property(c => c.MotivoBaja).HasMaxLength(300);
        b.HasOne<TipoCliente>().WithMany().HasForeignKey(c => c.TipoClienteId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(c => c.BajaPorUsuarioId);
        b.HasIndex(c => c.Nombre);
    }
}

internal sealed class PrecioEspecialConfiguracion : IEntityTypeConfiguration<PrecioEspecial>
{
    public void Configure(EntityTypeBuilder<PrecioEspecial> b)
    {
        b.ToTable("PreciosEspeciales");
        b.HasOne<Cliente>().WithMany().HasForeignKey(p => p.ClienteId);
        b.HasOne<Producto>().WithMany().HasForeignKey(p => p.ProductoId);
        b.HasIndex(p => new { p.ClienteId, p.ProductoId }).IsUnique();
    }
}

internal sealed class VentaConfiguracion : IEntityTypeConfiguration<Venta>
{
    public void Configure(EntityTypeBuilder<Venta> b)
    {
        b.ToTable("Ventas");

        // RN-07: el folio es único (una venta en captura aún no tiene folio).
        b.Property(v => v.Folio).HasConversion(new FolioANumero(SerieFolio.Ticket));
        b.HasIndex(v => v.Folio).IsUnique();

        b.HasOne<TurnoCaja>().WithMany().HasForeignKey(v => v.TurnoId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(v => v.UsuarioId);
        b.HasOne<Cliente>().WithMany().HasForeignKey(v => v.ClienteId);
        b.HasOne<TipoCliente>().WithMany().HasForeignKey(v => v.TipoClienteId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(v => v.DescuentoAutorizadoPor);
        b.HasOne<Usuario>().WithMany().HasForeignKey(v => v.CanceladaAutorizadaPor);

        // Venta y pedido se apuntan entre sí; se deja solo el índice para no crear un ciclo de llaves.
        b.HasIndex(v => v.PedidoId);

        b.Property(v => v.MotivoDescuento).HasMaxLength(500);
        b.Property(v => v.MotivoCancelacion).HasMaxLength(500);
        b.Ignore(v => v.Subtotal);
        b.Ignore(v => v.Total);

        b.HasMany(v => v.Renglones).WithOne().HasForeignKey("VentaId").IsRequired();
        b.Navigation(v => v.Renglones).HasField("_renglones");

        b.OwnsOne(v => v.Pago, pago => pago.ToTable("PagosVenta"));
    }
}

internal sealed class RenglonVentaConfiguracion : IEntityTypeConfiguration<RenglonVenta>
{
    public void Configure(EntityTypeBuilder<RenglonVenta> b)
    {
        b.ToTable("RenglonesVenta");
        b.Property(r => r.NombreProducto).HasMaxLength(120);
        b.HasOne<Producto>().WithMany().HasForeignKey(r => r.ProductoId);
        b.ComplexProperty(r => r.Cantidad, ConfigurarCantidad.En);
        b.Ignore(r => r.Importe);
    }
}

internal sealed class PedidoConfiguracion : IEntityTypeConfiguration<Pedido>
{
    public void Configure(EntityTypeBuilder<Pedido> b)
    {
        b.ToTable("Pedidos");
        b.Property(p => p.Folio).HasConversion(new FolioANumero(SerieFolio.Pedido));
        b.HasIndex(p => p.Folio).IsUnique();
        b.HasOne<Cliente>().WithMany().HasForeignKey(p => p.ClienteId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(p => p.UsuarioId);
        b.HasIndex(p => p.VentaId);
        b.HasIndex(p => new { p.Estado, p.EntregaUtc });
        b.Property(p => p.Nota).HasMaxLength(500);
        b.Property(p => p.MotivoCancelacion).HasMaxLength(500);
        b.Ignore(p => p.Total);

        b.HasMany(p => p.Renglones).WithOne().HasForeignKey("PedidoId").IsRequired();
        b.Navigation(p => p.Renglones).HasField("_renglones");
    }
}

internal sealed class RenglonPedidoConfiguracion : IEntityTypeConfiguration<RenglonPedido>
{
    public void Configure(EntityTypeBuilder<RenglonPedido> b)
    {
        b.ToTable("RenglonesPedido");
        b.Property(r => r.NombreProducto).HasMaxLength(120);
        b.HasOne<Producto>().WithMany().HasForeignKey(r => r.ProductoId);
        b.ComplexProperty(r => r.Cantidad, ConfigurarCantidad.En);
        b.Ignore(r => r.Importe);
    }
}

internal sealed class CuentaPorCobrarConfiguracion : IEntityTypeConfiguration<CuentaPorCobrar>
{
    public void Configure(EntityTypeBuilder<CuentaPorCobrar> b)
    {
        b.ToTable("CuentasPorCobrar");
        b.Property(c => c.FolioVenta).HasConversion(new FolioANumero(SerieFolio.Ticket));
        b.HasOne(c => c.Venta).WithMany().HasForeignKey(c => c.VentaId);
        b.HasIndex(c => c.VentaId).IsUnique();
        b.HasOne<Cliente>().WithMany().HasForeignKey(c => c.ClienteId);
        b.HasIndex(c => new { c.ClienteId, c.FechaVentaUtc });
        b.Ignore(c => c.EstaSaldada);
    }
}

internal sealed class AbonoConfiguracion : IEntityTypeConfiguration<Abono>
{
    public void Configure(EntityTypeBuilder<Abono> b)
    {
        b.ToTable("Abonos");
        b.Property(a => a.Folio).HasConversion(new FolioANumero(SerieFolio.Abono));
        b.HasIndex(a => a.Folio).IsUnique();
        b.HasOne<Cliente>().WithMany().HasForeignKey(a => a.ClienteId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(a => a.UsuarioId);
        b.HasOne<TurnoCaja>().WithMany().HasForeignKey(a => a.TurnoId);
        b.HasMany(a => a.Aplicaciones).WithOne().HasForeignKey("AbonoId").IsRequired();
        b.Navigation(a => a.Aplicaciones).HasField("_aplicaciones");
    }
}

internal sealed class AplicacionAbonoConfiguracion : IEntityTypeConfiguration<AplicacionAbono>
{
    public void Configure(EntityTypeBuilder<AplicacionAbono> b)
    {
        b.ToTable("AplicacionesAbono");
        b.HasOne(a => a.Cuenta).WithMany().HasForeignKey("CuentaPorCobrarId").IsRequired();
    }
}

internal sealed class CategoriaGastoConfiguracion : IEntityTypeConfiguration<CategoriaGasto>
{
    public void Configure(EntityTypeBuilder<CategoriaGasto> b)
    {
        b.ToTable("CategoriasGasto");
        b.Property(c => c.Nombre).HasMaxLength(80);
        b.HasIndex(c => c.Nombre).IsUnique();
    }
}

internal sealed class GastoConfiguracion : IEntityTypeConfiguration<Gasto>
{
    public void Configure(EntityTypeBuilder<Gasto> b)
    {
        b.ToTable("Gastos");
        b.HasOne<CategoriaGasto>().WithMany().HasForeignKey(g => g.CategoriaGastoId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(g => g.UsuarioId);
        b.HasOne<TurnoCaja>().WithMany().HasForeignKey(g => g.TurnoId);
        b.Property(g => g.Proveedor).HasMaxLength(120);
        b.Property(g => g.Comprobante).HasMaxLength(60);
        b.Property(g => g.Nota).HasMaxLength(500);
        b.HasIndex(g => g.FechaUtc);
    }
}

internal sealed class GastoRecurrenteConfiguracion : IEntityTypeConfiguration<GastoRecurrente>
{
    public void Configure(EntityTypeBuilder<GastoRecurrente> b)
    {
        b.ToTable("GastosRecurrentes");
        b.Property(g => g.Nombre).HasMaxLength(120);
        b.Property(g => g.Proveedor).HasMaxLength(120);
        b.HasOne<CategoriaGasto>().WithMany().HasForeignKey(g => g.CategoriaGastoId);
    }
}

internal sealed class BitacoraConfiguracion : IEntityTypeConfiguration<Bitacora>
{
    public void Configure(EntityTypeBuilder<Bitacora> b)
    {
        b.ToTable("Bitacora");
        b.Property(r => r.Accion).HasMaxLength(80);
        b.Property(r => r.Detalle).HasMaxLength(2000);
        b.HasOne<Usuario>().WithMany().HasForeignKey(r => r.UsuarioId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(r => r.AutorizoId);
        b.HasIndex(r => r.FechaUtc);
    }
}

internal sealed class ConfiguracionConfiguracion : IEntityTypeConfiguration<Configuracion>
{
    public void Configure(EntityTypeBuilder<Configuracion> b)
    {
        b.ToTable("Configuracion");
        b.Property(c => c.NombreNegocio).HasMaxLength(120);
        b.Property(c => c.MaximoKgPorRenglon).HasConversion<CantidadAMilesimas>();
        b.Ignore(c => c.MontosRapidos);

        // D-115: las bases anteriores quedan con el ticket predeterminado (el de D-84).
        b.Property(c => c.DisenoTicket)
            .HasConversion(new DisenoTicketAJson())
            .HasDefaultValue(DisenoTicket.Predeterminado)
            .Metadata.SetValueComparer(new ValueComparer<DisenoTicket>(
                (a, z) => a == z,
                d => d.GetHashCode(),
                d => d));
        b.HasOne<TipoCliente>().WithMany().HasForeignKey(c => c.TipoClientePredeterminadoId);
    }
}

internal sealed class ContadorFolioConfiguracion : IEntityTypeConfiguration<ContadorFolio>
{
    public void Configure(EntityTypeBuilder<ContadorFolio> b)
    {
        b.ToTable("ContadoresFolio");
        b.HasIndex(c => c.Serie).IsUnique();
    }
}

internal static class ConfigurarCantidad
{
    // D-17: la cantidad se guarda en milésimas junto con su unidad.
    public static void En(ComplexPropertyBuilder<Dominio.Valores.Cantidad> cantidad)
    {
        cantidad.Property(c => c.Valor)
            .HasColumnName("CantidadMilesimas")
            .HasConversion(new CantidadAMilesimas());
        cantidad.Property(c => c.Unidad).HasColumnName("Unidad");
    }
}
