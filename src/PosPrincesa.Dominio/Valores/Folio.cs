using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Dominio.Valores;

/// <summary>Folio de ticket (T-0000), pedido (P-0000) o abono (A-0000, D-61). Lo genera <see cref="Entidades.ContadorFolio"/> (RN-07).</summary>
public readonly record struct Folio
{
    public Folio(SerieFolio serie, int numero)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numero, 1);
        Serie = serie;
        Numero = numero;
    }

    public SerieFolio Serie { get; }

    public int Numero { get; }

    public static string Prefijo(SerieFolio serie) => serie switch
    {
        SerieFolio.Ticket => "T",
        SerieFolio.Pedido => "P",
        _ => "A",
    };

    public override string ToString() => $"{Prefijo(Serie)}-{Numero:D4}";
}
