using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Datos;

// D-17: SQLite no tiene decimal exacto; se guardan enteros.

public sealed class DineroACentavos() : ValueConverter<Dinero, long>(
    dinero => dinero.Centavos,
    centavos => Dinero.DesdeCentavos(centavos));

public sealed class CantidadAMilesimas() : ValueConverter<decimal, long>(
    valor => (long)(valor * 1000m),
    milesimas => milesimas / 1000m);

public sealed class PorcentajeACentesimas() : ValueConverter<Porcentaje, long>(
    porcentaje => (long)(porcentaje.Valor * 100m),
    centesimas => Porcentaje.De(centesimas / 100m));

/// <summary>Guarda el número del folio; la serie la da la tabla (Ventas = T, Pedidos = P).</summary>
public sealed class FolioANumero(SerieFolio serie) : ValueConverter<Folio, int>(
    folio => folio.Numero,
    numero => new Folio(serie, numero));

/// <summary>SQLite devuelve las fechas sin zona; todas se guardaron en UTC (RNF-24).</summary>
public sealed class FechaUtc() : ValueConverter<DateTime, DateTime>(
    fecha => fecha.Kind == DateTimeKind.Utc ? fecha : fecha.ToUniversalTime(),
    fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc));

/// <summary>
/// D-115: el acomodo del ticket se guarda como JSON en una columna de texto de Configuracion. Si el texto no se
/// entiende (por ejemplo, un respaldo editado a mano), se usa el ticket predeterminado en lugar de fallar.
/// </summary>
public sealed class DisenoTicketAJson() : ValueConverter<DisenoTicket, string>(
    diseno => AJson(diseno),
    json => DeJson(json))
{
    public static string AJson(DisenoTicket d) => JsonSerializer.Serialize(new DisenoGuardado(
        d.Orden.Select(s => s.ToString()).ToList(),
        d.MostrarFechaHora,
        d.MostrarCajero,
        d.MostrarCliente,
        d.MostrarPrecioUnitario,
        d.MostrarPago,
        d.MostrarCambio,
        d.NombreGrande,
        d.TotalGrande,
        d.AlineacionEncabezado.ToString(),
        d.AlineacionPie.ToString()));

    public static DisenoTicket DeJson(string json)
    {
        try
        {
            var g = JsonSerializer.Deserialize<DisenoGuardado>(json);
            if (g is null)
            {
                return DisenoTicket.Predeterminado;
            }

            var orden = g.Orden.Select(Enum.Parse<SeccionTicket>).ToList();
            var con = DisenoTicket.ConOrden(
                DisenoTicket.Predeterminado with
                {
                    MostrarFechaHora = g.MostrarFechaHora,
                    MostrarCajero = g.MostrarCajero,
                    MostrarCliente = g.MostrarCliente,
                    MostrarPrecioUnitario = g.MostrarPrecioUnitario,
                    MostrarPago = g.MostrarPago,
                    MostrarCambio = g.MostrarCambio,
                    NombreGrande = g.NombreGrande,
                    TotalGrande = g.TotalGrande,
                    AlineacionEncabezado = Enum.Parse<AlineacionTicket>(g.AlineacionEncabezado),
                    AlineacionPie = Enum.Parse<AlineacionTicket>(g.AlineacionPie),
                },
                orden);
            return con.EsExito ? con.Valor : DisenoTicket.Predeterminado;
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return DisenoTicket.Predeterminado;
        }
    }

    private sealed record DisenoGuardado(
        List<string> Orden,
        bool MostrarFechaHora,
        bool MostrarCajero,
        bool MostrarCliente,
        bool MostrarPrecioUnitario,
        bool MostrarPago,
        bool MostrarCambio,
        bool NombreGrande,
        bool TotalGrande,
        string AlineacionEncabezado,
        string AlineacionPie);
}
