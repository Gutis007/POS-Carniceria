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
