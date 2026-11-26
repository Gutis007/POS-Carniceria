using System.Globalization;

namespace PosPrincesa.Dominio.Valores;

/// <summary>
/// Cantidad de dinero en pesos con 2 decimales. Todo valor se redondea al centavo con
/// redondeo comercial (<see cref="MidpointRounding.AwayFromZero"/>). Nunca usa double ni float.
/// </summary>
public readonly record struct Dinero : IComparable<Dinero>
{
    public Dinero(decimal valor)
    {
        Valor = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
    }

    public decimal Valor { get; }

    public static Dinero Cero => default;

    public long Centavos => (long)(Valor * 100m);

    public bool EsCero => Valor == 0m;

    public bool EsPositivo => Valor > 0m;

    public bool EsNegativo => Valor < 0m;

    public static Dinero Pesos(decimal valor) => new(valor);

    public static Dinero DesdeCentavos(long centavos) => new(centavos / 100m);

    public static Dinero Min(Dinero a, Dinero b) => a <= b ? a : b;

    public static Dinero Max(Dinero a, Dinero b) => a >= b ? a : b;

    public static Dinero Suma(IEnumerable<Dinero> montos) => montos.Aggregate(Cero, (total, m) => total + m);

    public static Dinero operator +(Dinero a, Dinero b) => new(a.Valor + b.Valor);

    public static Dinero operator -(Dinero a, Dinero b) => new(a.Valor - b.Valor);

    public static Dinero operator -(Dinero a) => new(-a.Valor);

    public static bool operator <(Dinero a, Dinero b) => a.Valor < b.Valor;

    public static bool operator >(Dinero a, Dinero b) => a.Valor > b.Valor;

    public static bool operator <=(Dinero a, Dinero b) => a.Valor <= b.Valor;

    public static bool operator >=(Dinero a, Dinero b) => a.Valor >= b.Valor;

    public int CompareTo(Dinero otro) => Valor.CompareTo(otro.Valor);

    public override string ToString()
    {
        var absoluto = Math.Abs(Valor).ToString("N2", CultureInfo.InvariantCulture);
        return EsNegativo ? $"-${absoluto}" : $"${absoluto}";
    }
}
