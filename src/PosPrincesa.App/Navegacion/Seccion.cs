namespace PosPrincesa.App.Navegacion;

// El orden de los valores es el orden del menú superior (CLAUDE.md, sección 9).
public enum Seccion
{
    Inicio,
    Ventas,
    Clientes,
    Gastos,
    Corte,
    Reportes,
    Catalogo,
    Ajustes,
}

public static class SeccionExtensiones
{
    public static string Texto(this Seccion seccion) => seccion switch
    {
        Seccion.Catalogo => "Catálogo",
        _ => seccion.ToString(),
    };
}
