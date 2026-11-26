using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

public sealed class Cliente : Entidad
{
    private Cliente()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public int TipoClienteId { get; private set; }

    public string? Telefono { get; private set; }

    public string? Nota { get; private set; }

    public Dinero LimiteCredito { get; private set; }

    public int PlazoDias { get; private set; }

    // RN-20: la baja es Activo = false; el historial se conserva.
    public bool Activo { get; private set; }

    /// <summary>Pantalla 05f: cuándo, quién y por qué se dio de baja. Nulos mientras está activo.</summary>
    public DateTime? FechaBajaUtc { get; private set; }

    public int? BajaPorUsuarioId { get; private set; }

    public string? MotivoBaja { get; private set; }

    /// <summary>D-11: lo que sobró de un abono; se usa en la siguiente venta a crédito.</summary>
    public Dinero SaldoAFavor { get; private set; }

    public static Resultado<Cliente> Crear(string nombre, int tipoClienteId, string? telefono = null, string? nota = null)
    {
        var cliente = new Cliente { Activo = true };
        var resultado = cliente.Editar(nombre, tipoClienteId, telefono, nota);
        return resultado.EsExito ? Resultado.Exito(cliente) : Resultado<Cliente>.DesdeFalla(resultado);
    }

    public Resultado Editar(string nombre, int tipoClienteId, string? telefono, string? nota)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado.Falla("cliente.sin-nombre", "Escribe el nombre del cliente.");
        }

        Nombre = nombre.Trim();
        TipoClienteId = tipoClienteId;
        Telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
        Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        return Resultado.Exito();
    }

    // RN-22: solo el Dueño; el permiso lo valida Aplicación con PoliticaPermisos.
    public Resultado CambiarCredito(Dinero limite, int plazoDias)
    {
        if (limite.EsNegativo)
        {
            return Resultado.Falla("cliente.limite-negativo", "El límite de crédito no puede ser negativo.");
        }

        if (plazoDias < 0)
        {
            return Resultado.Falla("cliente.plazo-negativo", "El plazo de pago no puede ser negativo.");
        }

        LimiteCredito = limite;
        PlazoDias = plazoDias;
        return Resultado.Exito();
    }

    // RN-20
    public Resultado DarDeBaja(Dinero saldoPendiente, int pedidosPendientes, int usuarioId, string? motivo, DateTime ahoraUtc)
    {
        var evaluacion = PoliticaBajaCliente.Evaluar(this, saldoPendiente, pedidosPendientes);
        if (evaluacion.EsExito)
        {
            Activo = false;
            FechaBajaUtc = ahoraUtc;
            BajaPorUsuarioId = usuarioId;
            MotivoBaja = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        }

        return evaluacion;
    }

    // RN-20: vuelve con todo su historial; la baja anterior queda en la bitácora.
    public void Reactivar()
    {
        Activo = true;
        FechaBajaUtc = null;
        BajaPorUsuarioId = null;
        MotivoBaja = null;
    }

    internal void AgregarSaldoAFavor(Dinero monto) => SaldoAFavor += monto;

    /// <summary>Toma hasta <paramref name="maximo"/> del saldo a favor y devuelve lo que tomó.</summary>
    internal Dinero UsarSaldoAFavor(Dinero maximo)
    {
        var usado = Dinero.Min(SaldoAFavor, maximo);
        SaldoAFavor -= usado;
        return usado;
    }
}
