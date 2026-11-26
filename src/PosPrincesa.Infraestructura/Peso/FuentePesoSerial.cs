using PosPrincesa.Aplicacion.Puertos;

namespace PosPrincesa.Infraestructura.Peso;

/// <summary>
/// D-111: báscula por puerto serie con su propio protocolo (versión 2). Usa el puerto, la velocidad y el comando
/// elegidos en Ajustes. No se ha probado con la báscula real (Q-41).
/// </summary>
public sealed class FuentePesoSerial(IRepositorioConfiguracion configuracion, IPuertoSerial serie) : IFuentePeso
{
    private static readonly TimeSpan Espera = TimeSpan.FromMilliseconds(1200);

    public async Task<LecturaPeso> LeerAsync(CancellationToken cancelacion = default)
    {
        var c = await configuracion.ObtenerAsync(cancelacion);
        return c.BasculaPuerto is { } puerto
            ? await ProbarAsync(puerto, c.BasculaBaudios, c.BasculaComando, cancelacion)
            : LecturaPeso.SinBascula;
    }

    public Task<LecturaPeso> ProbarAsync(string puerto, int baudios, string? comando, CancellationToken cancelacion = default) =>
        Task.Run(() => Leer(puerto, baudios, comando), cancelacion);

    public IReadOnlyList<string> PuertosDisponibles()
    {
        try
        {
            return serie.Puertos();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return [];
        }
    }

    private LecturaPeso Leer(string puerto, int baudios, string? comando)
    {
        string? renglon;
        try
        {
            renglon = serie.Consultar(puerto, baudios, InterpreteBascula.Comando(comando), Espera);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return LecturaPeso.ConProblema($"No se pudo abrir la báscula en {puerto}. Revisa que esté conectada y encendida, y que el puerto sea el correcto. ({error.Message})");
        }

        if (renglon is null)
        {
            return LecturaPeso.ConProblema("La báscula no respondió. Revisa el cable, la velocidad y el comando en Ajustes.");
        }

        var (kilos, estable) = InterpreteBascula.Interpretar(renglon);
        if (kilos is not { } peso)
        {
            return LecturaPeso.ConProblema($"Llegó algo de la báscula pero no se entiende: \"{renglon.Trim()}\". Revisa la velocidad en Ajustes.");
        }

        if (peso < 0)
        {
            return LecturaPeso.ConProblema("La báscula marca un peso negativo. Quita lo que tenga encima y ponla en cero.");
        }

        return new LecturaPeso(true, peso, estable, null);
    }
}
