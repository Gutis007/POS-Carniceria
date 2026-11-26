using PosPrincesa.Aplicacion.Puertos;

namespace PosPrincesa.Infraestructura.Peso;

/// <summary>v1 (D-02): la cantidad se escribe con el teclado; no hay báscula conectada.</summary>
public sealed class FuentePesoTeclado : IFuentePeso
{
    public Task<decimal?> LeerKilosAsync(CancellationToken cancelacion = default) => Task.FromResult<decimal?>(null);
}
