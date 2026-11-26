using System.Globalization;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Dominio.Valores;

/// <summary>
/// Cantidad vendida: kilos con hasta 3 decimales o piezas enteras.
/// Solo se crea validada (<see cref="Crear"/>, RN-12) o desde datos ya guardados (<see cref="DesdeMilesimas"/>).
/// </summary>
public readonly record struct Cantidad
{
    private Cantidad(decimal valor, UnidadVenta unidad)
    {
        Valor = valor;
        Unidad = unidad;
    }

    public decimal Valor { get; }

    public UnidadVenta Unidad { get; }

    public long Milesimas => (long)(Valor * 1000m);

    public static Resultado<Cantidad> Crear(decimal valor, UnidadVenta unidad, decimal maximoKg) =>
        ValidadorCantidad.Validar(valor, unidad, maximoKg);

    // Para reconstruir valores leídos del almacenamiento, que se validaron al capturarse.
    public static Cantidad DesdeMilesimas(long milesimas, UnidadVenta unidad) => new(milesimas / 1000m, unidad);

    internal static Cantidad SinValidar(decimal valor, UnidadVenta unidad) => new(valor, unidad);

    public override string ToString() => Unidad == UnidadVenta.Kilo
        ? $"{Valor.ToString("0.000", CultureInfo.InvariantCulture)} kg"
        : $"{Valor.ToString("0", CultureInfo.InvariantCulture)} pza";
}
