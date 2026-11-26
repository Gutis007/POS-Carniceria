using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

public sealed record CategoriaGastoDto(int Id, string Nombre);

/// <summary>Renglón de "Editar categorías" (D-75). Id 0 = categoría nueva.</summary>
public sealed record CategoriaGastoEdicion(int Id, string Nombre, bool Activa);

/// <summary>Renglón de "Gastos de hoy" (pantalla 08).</summary>
public sealed record GastoHoyDto(DateTime HoraLocal, string Categoria, string Detalle, Dinero Monto);

/// <summary>Gasto recurrente en "Próximos gastos recurrentes" (RF-46): días que faltan y si ya toca avisar.</summary>
public sealed record RecurrenteDto(
    int Id,
    string Nombre,
    DateOnly ProximoPago,
    int DiasParaPago,
    Dinero Monto,
    bool Aproximado,
    bool EnAviso,
    FormaPago FormaPagoHabitual,
    string? Proveedor);

/// <summary>Pantallas 08 y 08d.</summary>
public sealed record GastosPantallaDto(
    IReadOnlyList<CategoriaGastoDto> Categorias,
    IReadOnlyList<GastoHoyDto> GastosHoy,
    Dinero TotalHoy,
    Dinero EfectivoHoy,
    IReadOnlyList<RecurrenteDto> Recurrentes,
    bool PuedeRecurrentesYRetiros,
    string Usuario);

public sealed record GastoNuevo(int CategoriaId, Dinero Monto, FormaPago FormaPago, string? Proveedor, string? Comprobante, string? Nota);

public sealed record RecurrenteNuevo(
    string Nombre, int CategoriaId, Dinero Monto, bool Aproximado, FrecuenciaGasto Frecuencia, int Dia, int AvisarDiasAntes,
    FormaPago FormaPagoHabitual, string? Proveedor);

/// <summary>Vista previa de la ventana 08c: primer aviso y primer pago.</summary>
public sealed record VistaRecurrenteDto(DateOnly PrimerAviso, DateOnly PrimerPago);

/// <summary>Renglón de "Movimientos de hoy" (pantalla 08b).</summary>
public sealed record MovimientoHoyDto(DateTime HoraLocal, TipoMovimientoEfectivo Tipo, string? Motivo, string Usuario, Dinero Monto);

/// <summary>Pantalla 08b: movimientos del día y el turno que afectan (el que está abierto en la caja, D-33).</summary>
public sealed record MovimientosHoyDto(IReadOnlyList<MovimientoHoyDto> Movimientos, string? Turno);
