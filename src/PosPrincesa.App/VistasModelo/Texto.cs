namespace PosPrincesa.App.VistasModelo;

/// <summary>Ayudas para redactar mensajes en lenguaje cotidiano.</summary>
public static class Texto
{
    /// <summary>"A", "A y B", "A, B y C".</summary>
    public static string Unir(IReadOnlyList<string> partes) => partes.Count switch
    {
        0 => string.Empty,
        1 => partes[0],
        _ => $"{string.Join(", ", partes.Take(partes.Count - 1))} y {partes[^1]}",
    };

    /// <summary>RN-09: el estado de una cuenta siempre con texto, además del color (sección 9).</summary>
    public static string Estado(PosPrincesa.Dominio.Enumeraciones.EstadoCuenta estado) => estado switch
    {
        PosPrincesa.Dominio.Enumeraciones.EstadoCuenta.Vencida => "Vencida",
        PosPrincesa.Dominio.Enumeraciones.EstadoCuenta.PorVencer => "Por vencer",
        _ => "Al corriente",
    };
}
