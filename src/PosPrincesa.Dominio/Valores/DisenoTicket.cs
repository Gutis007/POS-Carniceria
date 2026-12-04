using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Dominio.Valores;

/// <summary>
/// D-115: acomodo del ticket de venta que elige el Dueño en Ajustes: orden de las secciones, qué datos se
/// imprimen y el tamaño y la alineación. Lo usan el ticket al cobrar y su reimpresión (F9); el comprobante
/// de abono no cambia. <see cref="Predeterminado"/> es el ticket como se imprimía antes de D-115.
/// </summary>
public sealed record DisenoTicket
{
    public static readonly IReadOnlyList<SeccionTicket> OrdenOriginal =
        [SeccionTicket.Encabezado, SeccionTicket.DatosVenta, SeccionTicket.Productos, SeccionTicket.Totales, SeccionTicket.Pie];

    public static readonly DisenoTicket Predeterminado = new();

    // PENDIENTE-CONFIRMAR (P-11): el folio, los productos con su importe y el TOTAL siempre se imprimen;
    // por eso no tienen casilla para ocultarlos.
    public IReadOnlyList<SeccionTicket> Orden { get; private init; } = OrdenOriginal;

    public bool MostrarFechaHora { get; init; } = true;

    public bool MostrarCajero { get; init; } = true;

    public bool MostrarCliente { get; init; } = true;

    /// <summary>Cantidad × precio por kilo o por pieza debajo de cada producto.</summary>
    public bool MostrarPrecioUnitario { get; init; } = true;

    /// <summary>Forma de pago y lo que se recibió.</summary>
    public bool MostrarPago { get; init; } = true;

    public bool MostrarCambio { get; init; } = true;

    /// <summary>Nombre del negocio a doble ancho y doble alto.</summary>
    public bool NombreGrande { get; init; } = true;

    /// <summary>TOTAL a doble alto.</summary>
    public bool TotalGrande { get; init; } = true;

    /// <summary>Nombre del negocio y texto del encabezado.</summary>
    public AlineacionTicket AlineacionEncabezado { get; init; } = AlineacionTicket.Centrado;

    public AlineacionTicket AlineacionPie { get; init; } = AlineacionTicket.Centrado;

    /// <summary>D-115: cada sección aparece una sola vez y no falta ninguna.</summary>
    public static Resultado<DisenoTicket> ConOrden(DisenoTicket diseno, IReadOnlyList<SeccionTicket> orden)
    {
        if (orden.Count != OrdenOriginal.Count || OrdenOriginal.Any(s => !orden.Contains(s)))
        {
            return Resultado.Falla<DisenoTicket>(
                "ticket.orden", "El ticket debe tener las cinco secciones, cada una una sola vez.");
        }

        return Resultado.Exito(diseno with { Orden = orden.ToList() });
    }

    /// <summary>Sube (−1) o baja (+1) una sección un lugar; en la orilla no se mueve.</summary>
    public DisenoTicket Mover(SeccionTicket seccion, int direccion)
    {
        var orden = Orden.ToList();
        var i = orden.IndexOf(seccion);
        var j = i + Math.Sign(direccion);
        if (i < 0 || j < 0 || j >= orden.Count)
        {
            return this;
        }

        (orden[i], orden[j]) = (orden[j], orden[i]);
        return this with { Orden = orden };
    }

    public static string Nombre(SeccionTicket seccion) => seccion switch
    {
        SeccionTicket.Encabezado => "Encabezado",
        SeccionTicket.DatosVenta => "Datos de la venta",
        SeccionTicket.Productos => "Productos",
        SeccionTicket.Totales => "Totales y pago",
        SeccionTicket.Pie => "Pie",
        _ => seccion.ToString(),
    };

    /// <summary>Texto para la bitácora (D-91): se compara antes y después para saber si cambió.</summary>
    public string Descripcion()
    {
        var ocultos = new (bool Mostrar, string Dato)[]
        {
            (MostrarFechaHora, "fecha y hora"),
            (MostrarCajero, "quién atendió"),
            (MostrarCliente, "cliente"),
            (MostrarPrecioUnitario, "precio por unidad"),
            (MostrarPago, "forma de pago"),
            (MostrarCambio, "cambio"),
        }.Where(d => !d.Mostrar).Select(d => d.Dato).ToList();

        return string.Join("; ",
            $"orden {string.Join(", ", Orden.Select(Nombre))}",
            ocultos.Count == 0 ? "imprime todos los datos" : $"sin {string.Join(", ", ocultos)}",
            NombreGrande ? "nombre grande" : "nombre normal",
            TotalGrande ? "TOTAL grande" : "TOTAL normal",
            $"encabezado {Texto(AlineacionEncabezado)}",
            $"pie {Texto(AlineacionPie)}");
    }

    public bool Equals(DisenoTicket? otro) => otro is not null && Descripcion() == otro.Descripcion();

    public override int GetHashCode() => Descripcion().GetHashCode(StringComparison.Ordinal);

    private static string Texto(AlineacionTicket a) => a == AlineacionTicket.Centrado ? "centrado" : "a la izquierda";
}
