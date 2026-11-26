using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Dominio.Reglas;

/// <summary>
/// D-100: el código que manda el escáner (o que se escribe) para un producto por pieza. No se revisa el
/// dígito verificador: el escáner ya lo revisa y así sirven EAN, UPC y los códigos propios de cada proveedor.
/// </summary>
public static class ValidadorCodigoBarras
{
    public const int LargoMinimo = 4;

    public const int LargoMaximo = 48;

    public static string? Normalizar(string? codigo) => string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim();

    public static Resultado Validar(string codigo)
    {
        if (codigo.Length is < LargoMinimo or > LargoMaximo || codigo.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c > '~'))
        {
            return Resultado.Falla(
                "producto.codigo-barras",
                $"\"{codigo}\" no parece un código de barras. Debe tener de {LargoMinimo} a {LargoMaximo} letras o números, sin espacios. Vuelve a escanearlo.");
        }

        return Resultado.Exito();
    }
}
