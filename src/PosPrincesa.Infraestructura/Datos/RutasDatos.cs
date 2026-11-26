namespace PosPrincesa.Infraestructura.Datos;

/// <summary>Ubicación de los datos: %LOCALAPPDATA%\PosPrincesa (CLAUDE.md, sección 10).</summary>
public sealed record RutasDatos(string Carpeta)
{
    public static RutasDatos Predeterminadas { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PosPrincesa"));

    public string ArchivoDatos => Path.Combine(Carpeta, "datos.db");

    public string CarpetaRespaldos => Path.Combine(Carpeta, "Respaldos");

    public string CadenaConexion => $"Data Source={ArchivoDatos};Foreign Keys=True";
}
