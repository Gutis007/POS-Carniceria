using Microsoft.EntityFrameworkCore;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Datos;

public sealed class UnidadDeTrabajoEf(PosDbContext contexto) : IUnidadDeTrabajo
{
    // SaveChanges de EF ya es una sola transacción: todo se guarda o nada.
    public Task GuardarAsync(CancellationToken cancelacion = default) => contexto.SaveChangesAsync(cancelacion);

    public async Task EnTransaccionAsync(Func<Task> trabajo, CancellationToken cancelacion = default)
    {
        await using var transaccion = await contexto.Database.BeginTransactionAsync(cancelacion);
        await trabajo();
        await transaccion.CommitAsync(cancelacion);
    }
}

public sealed class AlmacenBitacoraEf(PosDbContext contexto) : IAlmacenBitacora
{
    public void Agregar(Bitacora registro) => contexto.Bitacora.Add(registro);

    public async Task<IReadOnlyList<Bitacora>> EntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
        await contexto.Bitacora.AsNoTracking()
            .Where(b => b.FechaUtc >= desdeUtc && b.FechaUtc < hastaUtc)
            .OrderByDescending(b => b.FechaUtc).ThenByDescending(b => b.Id)
            .ToListAsync(cancelacion);
}

public sealed class GeneradorFoliosEf(PosDbContext contexto) : IGeneradorFolios
{
    // RN-07: el contador cambia en memoria y se guarda con la venta o el pedido, en la misma transacción.
    // Si esa transacción falla, el contador tampoco avanza. Una sola computadora por negocio: no hay
    // escrituras simultáneas desde otro equipo, y el índice único de folio es la última defensa.
    public async Task<Folio> ProximoAsync(SerieFolio serie, CancellationToken cancelacion = default)
    {
        var ultimo = await contexto.ContadoresFolio.AsNoTracking().Where(c => c.Serie == serie).Select(c => c.Ultimo).SingleAsync(cancelacion);
        return new Folio(serie, ultimo + 1);
    }

    public async Task<Folio> SiguienteAsync(SerieFolio serie, CancellationToken cancelacion = default)
    {
        var contador = await contexto.ContadoresFolio.SingleAsync(c => c.Serie == serie, cancelacion);
        return contador.Siguiente();
    }
}
