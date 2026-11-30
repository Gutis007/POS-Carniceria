using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Dominio.Reglas;

/// <summary>
/// D-100 y D-109: el código que manda el escáner (o que se escribe) para cualquier producto, por kilo o por pieza.
/// No se revisa el dígito verificador: el escáner ya lo revisa y así sirven EAN, UPC y los códigos propios de cada
/// proveedor. Sin largo mínimo; hasta 48 caracteres y sin espacios.
/// </summary>
public static class ValidadorCodigoBarras
{
    public const int LargoMinimo = 1;

    public const int LargoMaximo = 48;

    public static string? Normalizar(string? codigo) => string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim();

    public static Resultado Validar(string codigo)
    {
        if (codigo.Length is < LargoMinimo or > LargoMaximo || codigo.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c > '~'))
        {
            return Resultado.Falla(
                "producto.codigo-barras",
                $"\"{codigo}\" no sirve como código de barras: puede tener hasta {LargoMaximo} letras, números o signos, sin espacios ni acentos. Vuelve a escanearlo.");
        }

        return Resultado.Exito();
    }
}
