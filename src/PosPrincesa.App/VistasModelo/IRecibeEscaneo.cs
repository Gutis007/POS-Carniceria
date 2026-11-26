namespace PosPrincesa.App.VistasModelo;

/// <summary>D-100: pantallas donde trabaja el lector de código de barras (Ventas y Catálogo).</summary>
public interface IRecibeEscaneo
{
    Task EscanearAsync(string codigo);
}
