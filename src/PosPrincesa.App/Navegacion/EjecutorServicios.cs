using Microsoft.Extensions.DependencyInjection;

namespace PosPrincesa.App.Navegacion;

/// <summary>
/// D-27: cada llamada a un servicio de Aplicación corre en su propio alcance de DI, con su propio
/// DbContext, y fuera del hilo de la interfaz para que la pantalla no se congele (RNF-01).
/// </summary>
public interface IEjecutorServicios
{
    Task<TResultado> EjecutarAsync<TServicio, TResultado>(Func<TServicio, Task<TResultado>> accion)
        where TServicio : notnull;
}

public sealed class EjecutorServicios(IServiceScopeFactory alcances) : IEjecutorServicios
{
    public Task<TResultado> EjecutarAsync<TServicio, TResultado>(Func<TServicio, Task<TResultado>> accion)
        where TServicio : notnull =>
        Task.Run(async () =>
        {
            await using var alcance = alcances.CreateAsyncScope();
            return await accion(alcance.ServiceProvider.GetRequiredService<TServicio>());
        });
}
