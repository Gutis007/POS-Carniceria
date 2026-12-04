using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Entidades;

/// <summary>Registro de la bitácora. Solo se agrega: no tiene métodos para editar ni borrar (RNF-25).</summary>
public sealed class Bitacora : Entidad
{
    private Bitacora()
    {
    }

    public Bitacora(DateTime fechaUtc, int? usuarioId, string accion, string detalle, int? autorizoId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accion);
        FechaUtc = fechaUtc;
        UsuarioId = usuarioId;
        Accion = accion;
        Detalle = detalle;
        AutorizoId = autorizoId;
    }

    public DateTime FechaUtc { get; private init; }

    public int? UsuarioId { get; private init; }

    public string Accion { get; private init; } = string.Empty;

    public string Detalle { get; private init; } = string.Empty;

    public int? AutorizoId { get; private init; }
}

/// <summary>Configuración del negocio. Una sola fila.</summary>
public sealed class Configuracion : Entidad
{
    public string NombreNegocio { get; set; } = "Carnicería Princesa";

    public byte[]? Logo { get; set; }

    public Porcentaje LimiteDescuento { get; set; } = Porcentaje.De(10m);

    public int UmbralPorVencerDias { get; set; } = 3;

    public decimal MaximoKgPorRenglon { get; set; } = 100m;

    public string? EncabezadoTicket { get; set; }

    public string? PieTicket { get; set; }

    /// <summary>D-115: acomodo del ticket de venta (orden, datos que se imprimen, tamaño y alineación).</summary>
    public DisenoTicket DisenoTicket { get; set; } = DisenoTicket.Predeterminado;

    // D-43 (Q-07): montos rápidos de "Abrir caja". Los configura el Dueño en Ajustes (paso 11).
    public Dinero MontoRapido1 { get; set; } = Dinero.Pesos(500m);

    public Dinero MontoRapido2 { get; set; } = Dinero.Pesos(1000m);

    public Dinero MontoRapido3 { get; set; } = Dinero.Pesos(1500m);

    public IReadOnlyList<Dinero> MontosRapidos => [MontoRapido1, MontoRapido2, MontoRapido3];

    /// <summary>D-51 (Q-23): tipo de cliente con que empieza cada venta (Mostrador en la semilla).</summary>
    public int? TipoClientePredeterminadoId { get; set; }

    /// <summary>D-45 (Q-14): el Dueño eligió la plantilla de catálogo en su primer ingreso.</summary>
    public bool PlantillaUsada { get; set; }

    /// <summary>D-77: nombre de la impresora de Windows donde sale el ticket; null = sin impresora.</summary>
    public string? Impresora { get; set; }

    /// <summary>D-77: ancho del papel de la impresora térmica, 58 u 80 mm.</summary>
    public int? AnchoPapelMm { get; set; }

    /// <summary>Último respaldo que el Dueño guardó fuera de la computadora (memoria USB o disco).</summary>
    public DateTime? UltimoRespaldoExternoUtc { get; set; }

    /// <summary>D-96: tamaño de la interfaz en porcentaje (ver <see cref="Reglas.EscalaInterfaz"/>).</summary>
    public int EscalaInterfaz { get; set; } = Reglas.EscalaInterfaz.Predeterminada;

    /// <summary>D-111: puerto serie de la báscula (por ejemplo COM3); null = sin báscula, la cantidad se escribe.</summary>
    public string? BasculaPuerto { get; set; }

    /// <summary>D-111: velocidad del puerto serie de la báscula.</summary>
    public int BasculaBaudios { get; set; } = 9600;

    /// <summary>
    /// D-111: lo que se le manda a la báscula para pedir el peso, con \r, \n o \xHH para caracteres especiales;
    /// vacío si la báscula manda el peso sola, sin que se lo pidan.
    /// </summary>
    public string? BasculaComando { get; set; }
}

public sealed class ContadorFolio : Entidad
{
    private ContadorFolio()
    {
    }

    public ContadorFolio(SerieFolio serie, int ultimo = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ultimo);
        Serie = serie;
        Ultimo = ultimo;
    }

    public SerieFolio Serie { get; private set; }

    public int Ultimo { get; private set; }

    // RN-07: consecutivo y sin reutilizar. Se llama dentro de la transacción de la venta o el pedido.
    public Folio Siguiente()
    {
        Ultimo++;
        return new Folio(Serie, Ultimo);
    }
}
