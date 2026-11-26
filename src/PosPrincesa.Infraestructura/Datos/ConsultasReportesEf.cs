using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Infraestructura.Datos;

/// <summary>Consultas de solo lectura para Reportes. AsNoTracking: no se modifica nada.</summary>
public sealed class ConsultasReportesEf(PosDbContext contexto) : IConsultasReportes
{
    public async Task<IReadOnlyList<Venta>> VentasCobradasEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        await contexto.Ventas.AsNoTracking().Include(v => v.Renglones)
            .Where(v => v.CobradaUtc != null && v.CobradaUtc >= desdeUtc && v.CobradaUtc < hastaUtc
                && (v.Estado == EstadoVenta.Cobrada || v.Estado == EstadoVenta.Cancelada))
            .ToListAsync(cancelacion);

    public Task<int> VentasCanceladasEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        contexto.Ventas.CountAsync(v => v.Estado == EstadoVenta.Cancelada && v.CanceladaUtc >= desdeUtc && v.CanceladaUtc < hastaUtc, cancelacion);

    public async Task<IReadOnlyList<Abono>> AbonosEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        await contexto.Abonos.AsNoTracking().Where(a => a.FechaUtc >= desdeUtc && a.FechaUtc < hastaUtc).ToListAsync(cancelacion);

    public async Task<IReadOnlyList<TurnoCaja>> CortesEntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        await contexto.TurnosCaja.AsNoTracking()
            .Where(t => t.CierreUtc != null && t.CierreUtc >= desdeUtc && t.CierreUtc < hastaUtc)
            .OrderByDescending(t => t.CierreUtc)
            .ToListAsync(cancelacion);

    public Task<TurnoCaja?> UltimoCorteAsync(CancellationToken cancelacion = default) =>
        contexto.TurnosCaja.AsNoTracking().Where(t => t.CierreUtc != null).OrderByDescending(t => t.CierreUtc).FirstOrDefaultAsync(cancelacion);

    public async Task<IReadOnlyList<TurnoCaja>> TurnosAsync(IReadOnlyCollection<int> ids, CancellationToken cancelacion = default) =>
        await contexto.TurnosCaja.AsNoTracking().Where(t => ids.Contains(t.Id)).ToListAsync(cancelacion);

    public Task<int> EnBitacoraEntreAsync(string accion, DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        contexto.Bitacora.CountAsync(b => b.Accion == accion && b.FechaUtc >= desdeUtc && b.FechaUtc < hastaUtc, cancelacion);

    public async Task<IReadOnlyDictionary<int, string>> NombresUsuariosAsync(CancellationToken cancelacion = default) =>
        await contexto.Usuarios.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Nombre, cancelacion);
}
