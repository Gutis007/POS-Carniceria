namespace PosPrincesa.Dominio.Errores;

/// <summary>
/// Error de una validación de negocio. <see cref="Mensaje"/> está en lenguaje cotidiano:
/// dice qué pasó y qué hacer, y se puede mostrar tal cual en pantalla.
/// </summary>
public sealed record ErrorDeDominio(string Codigo, string Mensaje);

/// <summary>
/// Resultado de una operación de dominio. Las validaciones de negocio devuelven un resultado;
/// las excepciones se reservan para errores de programación (CLAUDE.md, sección 12).
/// </summary>
public class Resultado
{
    protected Resultado(IReadOnlyList<ErrorDeDominio> errores)
    {
        Errores = errores;
    }

    public IReadOnlyList<ErrorDeDominio> Errores { get; }

    public bool EsExito => Errores.Count == 0;

    public bool EsFalla => !EsExito;

    public string MensajeError => string.Join(Environment.NewLine, Errores.Select(e => e.Mensaje));

    public static Resultado Exito() => new([]);

    public static Resultado Falla(string codigo, string mensaje) => new([new ErrorDeDominio(codigo, mensaje)]);

    public static Resultado Falla(IReadOnlyList<ErrorDeDominio> errores)
    {
        if (errores.Count == 0)
        {
            throw new ArgumentException("Una falla necesita al menos un error.", nameof(errores));
        }

        return new Resultado(errores);
    }

    public static Resultado<T> Exito<T>(T valor) => Resultado<T>.Exito(valor);

    public static Resultado<T> Falla<T>(string codigo, string mensaje) => Resultado<T>.Falla(codigo, mensaje);
}

public sealed class Resultado<T> : Resultado
{
    private readonly T? _valor;

    private Resultado(T? valor, IReadOnlyList<ErrorDeDominio> errores)
        : base(errores)
    {
        _valor = valor;
    }

    public T Valor => EsExito
        ? _valor!
        : throw new InvalidOperationException($"No hay valor porque la operación falló: {MensajeError}");

    public static Resultado<T> Exito(T valor) => new(valor, []);

    public static new Resultado<T> Falla(string codigo, string mensaje) =>
        new(default, [new ErrorDeDominio(codigo, mensaje)]);

    public static Resultado<T> DesdeFalla(Resultado otro)
    {
        if (otro.EsExito)
        {
            throw new ArgumentException("El resultado de origen no es una falla.", nameof(otro));
        }

        return new Resultado<T>(default, otro.Errores);
    }
}
