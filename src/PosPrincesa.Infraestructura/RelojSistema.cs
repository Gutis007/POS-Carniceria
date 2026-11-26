using PosPrincesa.Aplicacion.Puertos;

namespace PosPrincesa.Infraestructura;

public sealed class RelojSistema : IReloj
{
    // Colima usa la hora del centro; México no tiene horario de verano desde 2022.
    private static readonly TimeZoneInfo Zona = BuscarZona();

    public DateTime AhoraUtc => DateTime.UtcNow;

    public DateTime ALocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona);

    public DateTime AUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zona);

    private static TimeZoneInfo BuscarZona()
    {
        foreach (var id in new[] { "America/Mexico_City", "Central Standard Time (Mexico)" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zona))
            {
                return zona;
            }
        }

        throw new InvalidOperationException("Windows no tiene la zona horaria de la Ciudad de México.");
    }
}
