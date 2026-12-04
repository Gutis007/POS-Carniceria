using System.Globalization;
using System.Text;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Impresion;

/// <summary>Tamaño de letra de un renglón del ticket térmico.</summary>
public enum TamanoRenglon
{
    Normal,

    /// <summary>Doble alto: mismo ancho de columnas.</summary>
    AltoDoble,

    /// <summary>Doble ancho y doble alto: caben la mitad de las columnas.</summary>
    Grande,
}

/// <summary>Un renglón ya acomodado: lo mismo sale en la impresora (ESC/POS) y en la vista previa de Ajustes.</summary>
public sealed record RenglonImpreso(string Texto, bool Centrado = false, TamanoRenglon Tamano = TamanoRenglon.Normal, bool Negritas = false);

/// <summary>
/// D-115: acomoda el ticket de venta según <see cref="DisenoTicket"/>. Solo da formato: los importes ya vienen
/// calculados en el <see cref="Ticket"/>. Fuente A: 32 columnas en papel de 58 mm y 48 en 80 mm (D-84).
/// </summary>
public static class ArmadorTicket
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    public static int Columnas(int anchoPapelMm) => anchoPapelMm >= 80 ? 48 : 32;

    public static IReadOnlyList<RenglonImpreso> Armar(Ticket t, DisenoTicket d, int columnas)
    {
        var secciones = d.Orden
            .Select(s => s switch
            {
                SeccionTicket.Encabezado => Encabezado(t, d, columnas),
                SeccionTicket.DatosVenta => DatosVenta(t, d, columnas),
                SeccionTicket.Productos => Productos(t, d, columnas),
                SeccionTicket.Totales => Totales(t, d, columnas),
                SeccionTicket.Pie => Pie(t, d, columnas),
                _ => [],
            })
            .Where(s => s.Count > 0)
            .ToList();

        // Una línea de guiones entre secciones, como el ticket de D-84.
        var renglones = new List<RenglonImpreso>();
        for (var i = 0; i < secciones.Count; i++)
        {
            if (i > 0)
            {
                renglones.Add(new RenglonImpreso(new string('-', columnas)));
            }

            renglones.AddRange(secciones[i]);
        }

        return renglones;
    }

    /// <summary>
    /// Vista previa de Ajustes con una venta de ejemplo (la del ticket T-0123 de las pruebas de impresión).
    /// </summary>
    public static IReadOnlyList<RenglonImpreso> VistaPrevia(
        DisenoTicket d, string nombreNegocio, string? encabezado, string? pie, int? anchoPapelMm, DateTime ahoraLocal)
    {
        var ejemplo = new Ticket(
            string.IsNullOrWhiteSpace(nombreNegocio) ? "Nombre del negocio" : nombreNegocio.Trim(),
            encabezado,
            pie,
            new Folio(SerieFolio.Ticket, 123),
            ahoraLocal,
            "Ana",
            "Taquería (ejemplo)",
            [
                new TicketRenglon("Bistec", Cantidad.Crear(1.25m, UnidadVenta.Kilo, 100m).Valor, Dinero.Pesos(175m), Dinero.Pesos(218.75m)),
                new TicketRenglon("Salchicha pavo 500 g", Cantidad.Crear(2m, UnidadVenta.Pieza, 100m).Valor, Dinero.Pesos(43m), Dinero.Pesos(86m)),
            ],
            Dinero.Pesos(304.75m),
            Dinero.Cero,
            Dinero.Pesos(304.75m),
            "Efectivo",
            Dinero.Pesos(500m),
            Dinero.Pesos(195.25m));
        return Armar(ejemplo, d, Columnas(anchoPapelMm ?? 58));
    }

    private static List<RenglonImpreso> Encabezado(Ticket t, DisenoTicket d, int columnas)
    {
        var centrado = d.AlineacionEncabezado == AlineacionTicket.Centrado;
        var renglones = d.NombreGrande
            ? Partir(t.NombreNegocio, columnas / 2).Select(r => new RenglonImpreso(r, centrado, TamanoRenglon.Grande)).ToList()
            : Partir(t.NombreNegocio, columnas).Select(r => new RenglonImpreso(r, centrado, Negritas: true)).ToList();
        if (!string.IsNullOrWhiteSpace(t.Encabezado))
        {
            renglones.AddRange(Partir(t.Encabezado, columnas).Select(r => new RenglonImpreso(r, centrado)));
        }

        return renglones;
    }

    private static List<RenglonImpreso> DatosVenta(Ticket t, DisenoTicket d, int columnas)
    {
        var renglones = new List<RenglonImpreso>();
        var folio = $"Folio {t.Folio}";
        renglones.AddRange(d.MostrarFechaHora
            ? Columnas(folio, t.FechaLocal.ToString("dd/MM/yyyy HH:mm", Invariante), columnas)
            : [new RenglonImpreso(folio)]);
        if (d.MostrarCajero)
        {
            renglones.AddRange(Partir($"Atendió: {t.Cajero}", columnas).Select(r => new RenglonImpreso(r)));
        }

        if (d.MostrarCliente && !string.IsNullOrWhiteSpace(t.Cliente))
        {
            renglones.AddRange(Partir($"Cliente: {t.Cliente}", columnas).Select(r => new RenglonImpreso(r)));
        }

        return renglones;
    }

    private static List<RenglonImpreso> Productos(Ticket t, DisenoTicket d, int columnas)
    {
        var renglones = new List<RenglonImpreso>();
        foreach (var r in t.Renglones)
        {
            if (d.MostrarPrecioUnitario)
            {
                renglones.AddRange(Partir(r.Producto, columnas).Select(p => new RenglonImpreso(p)));
                var kilo = r.Cantidad.Unidad == UnidadVenta.Kilo;
                var cantidad = $"{r.Cantidad.Valor.ToString(kilo ? "0.000" : "0", Invariante)} {(kilo ? "kg" : "pza")}";
                renglones.AddRange(Columnas($"  {cantidad} x {r.PrecioUnitario}", r.Importe.ToString(), columnas));
            }
            else
            {
                renglones.AddRange(Columnas(r.Producto, r.Importe.ToString(), columnas));
            }
        }

        return renglones;
    }

    private static List<RenglonImpreso> Totales(Ticket t, DisenoTicket d, int columnas)
    {
        var renglones = new List<RenglonImpreso>();
        if (t.Descuento.EsPositivo)
        {
            renglones.AddRange(Columnas("Subtotal", t.Subtotal.ToString(), columnas));
            renglones.AddRange(Columnas("Descuento", $"-{t.Descuento}", columnas));
        }

        renglones.AddRange(Columnas("TOTAL", t.Total.ToString(), columnas)
            .Select(r => r with { Negritas = true, Tamano = d.TotalGrande ? TamanoRenglon.AltoDoble : TamanoRenglon.Normal }));
        if (d.MostrarPago)
        {
            renglones.AddRange(Columnas(t.FormaPago, t.Recibido.EsPositivo ? $"Recibí {t.Recibido}" : string.Empty, columnas));
        }

        if (d.MostrarCambio && t.Cambio.EsPositivo)
        {
            renglones.AddRange(Columnas("Cambio", t.Cambio.ToString(), columnas));
        }

        return renglones;
    }

    private static List<RenglonImpreso> Pie(Ticket t, DisenoTicket d, int columnas) =>
        string.IsNullOrWhiteSpace(t.Pie)
            ? []
            : Partir(t.Pie, columnas).Select(r => new RenglonImpreso(r, d.AlineacionPie == AlineacionTicket.Centrado)).ToList();

    /// <summary>Texto a la izquierda y monto a la derecha; si no caben, el monto baja de renglón.</summary>
    private static List<RenglonImpreso> Columnas(string izquierda, string derecha, int ancho)
    {
        if (izquierda.Length + 1 + derecha.Length <= ancho)
        {
            return [new RenglonImpreso(izquierda + new string(' ', ancho - izquierda.Length - derecha.Length) + derecha)];
        }

        var renglones = Partir(izquierda, ancho).Select(r => new RenglonImpreso(r)).ToList();
        renglones.Add(new RenglonImpreso(derecha.PadLeft(ancho)));
        return renglones;
    }

    /// <summary>Corta un texto en renglones del ancho del papel, sin partir palabras si se puede.</summary>
    public static IReadOnlyList<string> Partir(string texto, int ancho)
    {
        var renglones = new List<string>();
        foreach (var parrafo in texto.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            var actual = new StringBuilder();
            foreach (var palabra in parrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var resto = palabra;
                while (resto.Length > ancho)
                {
                    if (actual.Length > 0)
                    {
                        renglones.Add(actual.ToString());
                        actual.Clear();
                    }

                    renglones.Add(resto[..ancho]);
                    resto = resto[ancho..];
                }

                if (actual.Length > 0 && actual.Length + 1 + resto.Length > ancho)
                {
                    renglones.Add(actual.ToString());
                    actual.Clear();
                }

                actual.Append(actual.Length > 0 ? " " : string.Empty).Append(resto);
            }

            renglones.Add(actual.ToString());
        }

        return renglones;
    }
}
