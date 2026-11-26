using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

public enum PestanaReporte
{
    Ventas,
    Gastos,
    Cuentas,
    Descuentos,
    Cortes,
}

/// <summary>RF-58: cómo se agrupan las ventas en la tarjeta de desglose (D-79).</summary>
public enum TipoDesglose
{
    Producto,
    Categoria,
    TipoCliente,
    Cliente,
    Cajero,
    Turno,
}

/// <summary>Barra horizontal: nombre, monto, texto a la derecha y largo de 0 a 1 (lo calcula el servicio).</summary>
public sealed record BarraDto(string Nombre, Dinero Monto, string Detalle, decimal Proporcion);

/// <summary>Un día de la gráfica de RF-57. Las proporciones son contra el día más alto del periodo.</summary>
public sealed record DiaGraficaDto(DateOnly Dia, Dinero Ingresos, Dinero Egresos, decimal ProporcionIngresos, decimal ProporcionEgresos, bool EsMejorDia);

public enum GravedadAlerta
{
    Grave,
    Aviso,
}

/// <summary>RF-61: "Requiere atención".</summary>
public sealed record AlertaDto(GravedadAlerta Gravedad, string Titulo, string Detalle);

public sealed record UltimoCorteDto(DateTime CierreLocal, string Cajero, Dinero Diferencia);

/// <summary>Saldo de un cliente: tarjeta de Ventas y tabla de Cuentas por cobrar (04, 04c).</summary>
public sealed record SaldoClienteDto(int ClienteId, string Nombre, int Tickets, Dinero Saldo, Dinero Vencido, int DiasAtraso, EstadoCuenta Estado, DateOnly ProximoVencimiento);

/// <summary>Pantalla 04 Reportes · Ventas (RF-56 a RF-61).</summary>
public sealed record ReporteVentasDto(
    PeriodoReporte Periodo,
    Dinero Ingresos,
    Dinero Egresos,
    Dinero Saldo,
    Dinero IngresosPeriodoAnterior,
    int? CambioIngresos,
    UltimoCorteDto? UltimoCorte,
    IReadOnlyList<DiaGraficaDto> Dias,
    Dinero PromedioIngresos,
    decimal ProporcionPromedio,
    DiaGraficaDto? MejorDia,
    DiaGraficaDto? PeorDia,
    IReadOnlyList<AlertaDto> Alertas,
    IReadOnlyList<SaldoClienteDto> Cuentas,
    IReadOnlyDictionary<TipoDesglose, IReadOnlyList<BarraDto>> Desgloses);

public sealed record GastoGrandeDto(DateTime FechaLocal, string Concepto, Dinero Monto);

/// <summary>Pantalla 04b Reportes · Gastos.</summary>
public sealed record ReporteGastosDto(
    PeriodoReporte Periodo,
    Dinero Total,
    Dinero Efectivo,
    Dinero TransferenciaOTarjeta,
    Dinero Retiros,
    IReadOnlyList<BarraDto> PorCategoria,
    IReadOnlyList<GastoGrandeDto> MasGrandes,
    RecurrenteDto? ProximoRecurrente);

/// <summary>Pantalla 04c Reportes · Cuentas por cobrar. Los saldos son los de hoy; lo cobrado, el del periodo.</summary>
public sealed record ReporteCuentasDto(
    PeriodoReporte Periodo,
    DateOnly Hoy,
    int UmbralPorVencer,
    Dinero Total,
    Dinero Vencido,
    int ClientesVencidos,
    Dinero PorVencer,
    int TicketsPorVencer,
    Dinero Cobrado,
    int Abonos,
    IReadOnlyList<SaldoClienteDto> Clientes,
    IReadOnlyList<BarraDto> Antiguedad);

public sealed record DescuentoDto(DateTime FechaLocal, Folio Folio, string Cliente, string Cajero, decimal Porcentaje, Dinero Monto, string? Motivo, string? Autorizo, bool SobreLimite);

/// <summary>Pantalla 04d Reportes · Descuentos (RF-62).</summary>
public sealed record ReporteDescuentosDto(
    PeriodoReporte Periodo,
    Dinero Total,
    int Ventas,
    int SobreLimite,
    int Rechazados,
    Porcentaje Limite,
    IReadOnlyList<DescuentoDto> Descuentos,
    IReadOnlyList<BarraDto> PorCajero);

public sealed record CorteReporteDto(DateTime AperturaLocal, DateTime CierreLocal, string Cajero, Dinero Esperado, Dinero Contado, Dinero Diferencia, string? Motivo);

/// <summary>Pantalla 04e Reportes · Cortes de caja.</summary>
public sealed record ReporteCortesDto(
    PeriodoReporte Periodo,
    int Cortes,
    int Cuadraron,
    int Faltantes,
    Dinero MontoFaltante,
    int Sobrantes,
    Dinero MontoSobrante,
    IReadOnlyList<CorteReporteDto> Lista);
