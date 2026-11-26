using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

public sealed class Usuario : Entidad
{
    private Usuario()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public Rol Rol { get; private set; }

    /// <summary>Hash PBKDF2 del PIN de 4 dígitos. El PIN nunca se guarda en texto.</summary>
    public string HashPin { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public bool TienePin => HashPin.Length > 0;

    /// <summary>Dueño de la semilla base: fija su PIN la primera vez que entra (CLAUDE.md, sección 10).</summary>
    public static Usuario CrearDuenoInicial(string nombre = "Dueño") =>
        new() { Nombre = nombre, Rol = Rol.Dueno, HashPin = string.Empty, Activo = true };

    public Resultado FijarPinInicial(string hashPin)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hashPin);
        if (TienePin)
        {
            return Resultado.Falla("usuario.pin-ya-fijado", "Este usuario ya tiene PIN. Para cambiarlo, restablécelo con autorización del Dueño.");
        }

        HashPin = hashPin;
        return Resultado.Exito();
    }

    /// <summary>D-44 (Q-08): en su primer ingreso el Dueño de la semilla escribe su nombre y crea su PIN.</summary>
    public Resultado ConfigurarPrimerIngreso(string nombre, string hashPin)
    {
        var valido = ValidarNombre(nombre);
        if (valido.EsFalla)
        {
            return valido;
        }

        var pin = FijarPinInicial(hashPin);
        if (pin.EsExito)
        {
            Nombre = nombre.Trim();
        }

        return pin;
    }

    public const int LargoMaximoNombre = 80;

    public static Resultado ValidarNombre(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla("usuario.sin-nombre", "Escribe tu nombre.");
        }

        return nombre.Trim().Length <= LargoMaximoNombre
            ? Resultado.Exito()
            : Resultado.Falla("usuario.nombre-largo", $"El nombre puede tener hasta {LargoMaximoNombre} letras.");
    }

    public static Resultado<Usuario> Crear(string nombre, Rol rol, string hashPin)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla<Usuario>("usuario.sin-nombre", "Escribe el nombre del usuario.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(hashPin);
        return Resultado.Exito(new Usuario { Nombre = nombre.Trim(), Rol = rol, HashPin = hashPin, Activo = true });
    }

    // PENDIENTE-CONFIRMAR (P-07)
    public Resultado Desactivar(bool tieneTurnoAbierto)
    {
        if (tieneTurnoAbierto)
        {
            return Resultado.Falla("usuario.turno-abierto", $"{Nombre} tiene un turno abierto. Pídele que haga su corte antes de desactivarlo.");
        }

        Activo = false;
        return Resultado.Exito();
    }

    public void Reactivar() => Activo = true;

    // PENDIENTE-CONFIRMAR (P-06): restablecer el PIN de otro usuario pide el PIN del Dueño.
    public Resultado RestablecerPin(string nuevoHashPin, Usuario autorizo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nuevoHashPin);
        if (autorizo.Rol != Rol.Dueno || !autorizo.Activo)
        {
            return Resultado.Falla("usuario.pin-sin-autorizacion", "Para restablecer el PIN se necesita la autorización del Dueño.");
        }

        HashPin = nuevoHashPin;
        return Resultado.Exito();
    }
}

public sealed class TurnoCaja : Entidad
{
    private TurnoCaja()
    {
    }

    public int UsuarioId { get; private set; }

    public DateTime AperturaUtc { get; private set; }

    public Dinero FondoInicial { get; private set; }

    public DateTime? CierreUtc { get; private set; }

    public Dinero? EfectivoEsperado { get; private set; }

    public Dinero? EfectivoContado { get; private set; }

    public Dinero? Diferencia { get; private set; }

    public string? Motivo { get; private set; }

    public bool EstaAbierto => CierreUtc is null;

    public static Resultado<TurnoCaja> Abrir(int usuarioId, Dinero fondoInicial, DateTime ahoraUtc)
    {
        if (fondoInicial.EsNegativo)
        {
            return Resultado.Falla<TurnoCaja>("turno.fondo-negativo", "El fondo inicial no puede ser negativo.");
        }

        return Resultado.Exito(new TurnoCaja { UsuarioId = usuarioId, FondoInicial = fondoInicial, AperturaUtc = ahoraUtc });
    }

    /// <summary>Cierra el turno con el efectivo esperado de <see cref="Reglas.CalculadoraCorte"/> (RN-10).</summary>
    public Resultado Cerrar(Dinero efectivoEsperado, Dinero efectivoContado, string? motivo, DateTime ahoraUtc)
    {
        if (!EstaAbierto)
        {
            return Resultado.Falla("turno.ya-cerrado", "Este turno ya tiene su corte.");
        }

        if (efectivoContado.EsNegativo)
        {
            return Resultado.Falla("turno.contado-negativo", "El efectivo contado no puede ser negativo.");
        }

        var diferencia = Reglas.CalculadoraCorte.Diferencia(efectivoContado, efectivoEsperado);

        // PENDIENTE-CONFIRMAR (P-10): si no cuadra, hay que decir qué pasó.
        if (!diferencia.EsCero && string.IsNullOrWhiteSpace(motivo))
        {
            var texto = diferencia.EsNegativo ? $"Faltan {-diferencia}" : $"Sobran {diferencia}";
            return Resultado.Falla("turno.diferencia-sin-motivo", $"{texto}. Escribe qué pasó antes de cerrar el turno.");
        }

        EfectivoEsperado = efectivoEsperado;
        EfectivoContado = efectivoContado;
        Diferencia = diferencia;
        Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        CierreUtc = ahoraUtc;
        return Resultado.Exito();
    }
}

/// <summary>Retiro del dueño u otro ingreso de efectivo. Solo el Dueño. No es un gasto (RN-14).</summary>
public sealed class MovimientoEfectivo : Entidad
{
    private MovimientoEfectivo()
    {
    }

    public int TurnoId { get; private set; }

    public TipoMovimientoEfectivo Tipo { get; private set; }

    public Dinero Monto { get; private set; }

    public string? Motivo { get; private set; }

    public int UsuarioId { get; private set; }

    public DateTime FechaUtc { get; private set; }

    public static Resultado<MovimientoEfectivo> Registrar(
        int turnoId, TipoMovimientoEfectivo tipo, Dinero monto, string? motivo, int usuarioId, DateTime ahoraUtc)
    {
        if (!monto.EsPositivo)
        {
            return Resultado.Falla<MovimientoEfectivo>("movimiento.no-positivo", "El monto debe ser mayor que $0.00.");
        }

        return Resultado.Exito(new MovimientoEfectivo
        {
            TurnoId = turnoId,
            Tipo = tipo,
            Monto = monto,
            Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim(),
            UsuarioId = usuarioId,
            FechaUtc = ahoraUtc,
        });
    }
}
