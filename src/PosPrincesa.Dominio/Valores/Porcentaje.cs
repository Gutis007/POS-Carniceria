using System.Globalization;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Dominio.Valores;

/// <summary>Porcentaje entre 0 y 100, con hasta 2 decimales (por ejemplo 10.01 %).</summary>
public readonly record struct Porcentaje : IComparable<Porcentaje>
{
    private Porcentaje(decimal valor)
    {
        Valor = valor;
    }

    public decimal Valor { get; }

    public static Resultado<Porcentaje> Crear(decimal valor)
    {
        if (valor < 0m || valor > 100m)
        {
            return Resultado.Falla<Porcentaje>(
                "porcentaje.fuera-de-rango",
                $"El porcentaje debe estar entre 0 % y 100 %. Escribiste {valor.ToString("0.##", CultureInfo.InvariantCulture)} %.");
        }

        if (decimal.Round(valor, 2) != valor)
        {
            return Resultado.Falla<Porcentaje>(
                "porcentaje.decimales",
                "El porcentaje admite como máximo 2 decimales.");
        }

        return Resultado.Exito(new Porcentaje(valor));
    }

    /// <summary>Para valores fijos del sistema o de pruebas; lanza excepción si el valor no es válido.</summary>
    public static Porcentaje De(decimal valor)
    {
        var resultado = Crear(valor);
        return resultado.EsExito
            ? resultado.Valor
            : throw new ArgumentOutOfRangeException(nameof(valor), resultado.MensajeError);
    }

    /// <summary>Parte de <paramref name="monto"/> que representa este porcentaje, redondeada al centavo.</summary>
    public Dinero De(Dinero monto) => new(monto.Valor * Valor / 100m);

    public int CompareTo(Porcentaje otro) => Valor.CompareTo(otro.Valor);

    public static bool operator <(Porcentaje a, Porcentaje b) => a.Valor < b.Valor;

    public static bool operator >(Porcentaje a, Porcentaje b) => a.Valor > b.Valor;

    public static bool operator <=(Porcentaje a, Porcentaje b) => a.Valor <= b.Valor;

    public static bool operator >=(Porcentaje a, Porcentaje b) => a.Valor >= b.Valor;

    public override string ToString() => $"{Valor.ToString("0.##", CultureInfo.InvariantCulture)} %";
}
