using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Infraestructura.Datos.Semilla;

namespace PosPrincesa.Infraestructura.Datos;

public sealed class RepositorioUsuariosEf(PosDbContext contexto) : IRepositorioUsuarios
{
    public async Task<IReadOnlyList<Usuario>> ListarActivosAsync(CancellationToken cancelacion = default) =>
        await contexto.Usuarios.Where(u => u.Activo).ToListAsync(cancelacion);

    public Task<Usuario?> ObtenerAsync(int id, CancellationToken cancelacion = default) =>
        contexto.Usuarios.SingleOrDefaultAsync(u => u.Id == id, cancelacion);

    public Task<bool> ExisteNombreAsync(string nombre, int exceptoId, CancellationToken cancelacion = default)
    {
        var buscado = nombre.Trim().ToLower();
        return contexto.Usuarios.AnyAsync(u => u.Id != exceptoId && u.Nombre.ToLower() == buscado, cancelacion);
    }

    public async Task<IReadOnlyList<Usuario>> ListarTodosAsync(CancellationToken cancelacion = default) =>
        await contexto.Usuarios.OrderBy(u => u.Id).ToListAsync(cancelacion);

    public void Agregar(Usuario usuario) => contexto.Usuarios.Add(usuario);
}

public sealed class RepositorioTurnosEf(PosDbContext contexto) : IRepositorioTurnos
{
    public Task<TurnoCaja?> ObtenerAbiertoAsync(int usuarioId, CancellationToken cancelacion = default) =>
        contexto.TurnosCaja.SingleOrDefaultAsync(t => t.UsuarioId == usuarioId && t.CierreUtc == null, cancelacion);

    public Task<TurnoCaja?> ObtenerAsync(int turnoId, CancellationToken cancelacion = default) =>
        contexto.TurnosCaja.SingleOrDefaultAsync(t => t.Id == turnoId, cancelacion);

    public Task<TurnoCaja?> ObtenerAbiertoEnLaCajaAsync(CancellationToken cancelacion = default) =>
        contexto.TurnosCaja.Where(t => t.CierreUtc == null).OrderBy(t => t.AperturaUtc).FirstOrDefaultAsync(cancelacion);

    public void Agregar(TurnoCaja turno) => contexto.TurnosCaja.Add(turno);

    public async Task<MovimientosDelTurno> MovimientosAsync(int turnoId, CancellationToken cancelacion = default)
    {
        // Los renglones hacen falta para el total de cada venta.
        var ventas = await contexto.Ventas.Include(v => v.Renglones).Where(v => v.TurnoId == turnoId).ToListAsync(cancelacion);
        var abonos = await contexto.Abonos.Where(a => a.TurnoId == turnoId).ToListAsync(cancelacion);
        var gastos = await contexto.Gastos.Where(g => g.TurnoId == turnoId).ToListAsync(cancelacion);
        var movimientos = await contexto.MovimientosEfectivo.Where(m => m.TurnoId == turnoId).ToListAsync(cancelacion);
        return new MovimientosDelTurno(ventas, abonos, gastos, movimientos);
    }
}

public sealed class RepositorioConfiguracionEf(PosDbContext contexto) : IRepositorioConfiguracion
{
    public Task<Configuracion> ObtenerAsync(CancellationToken cancelacion = default) =>
        contexto.Configuracion.SingleAsync(cancelacion);
}

public sealed class PlantillaCatalogoEf(PosDbContext contexto) : IPlantillaCatalogo
{
    public async Task<bool> CatalogoVacioAsync(CancellationToken cancelacion = default) =>
        !await contexto.Categorias.AnyAsync(cancelacion);

    public Task<Resultado> AplicarAsync(CancellationToken cancelacion = default) =>
        PlantillaCatalogo.AplicarAsync(contexto, cancelacion);

    public Task<bool> PlantillaUsadaAsync(CancellationToken cancelacion = default) =>
        contexto.Configuracion.Select(c => c.PlantillaUsada).SingleAsync(cancelacion);
}
