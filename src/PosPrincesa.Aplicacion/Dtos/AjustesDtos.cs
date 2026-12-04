using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

/// <summary>Renglón de la lista "Usuarios" de Ajustes (RF-03).</summary>
public sealed record UsuarioListaDto(int Id, string Nombre, Rol Rol, bool Activo, bool EsYo);

/// <summary>Pantalla 12 Ajustes.</summary>
public sealed record AjustesDto(
    string NombreNegocio,
    byte[]? Logo,
    decimal LimiteDescuento,
    int UmbralPorVencer,
    decimal MaximoKg,
    IReadOnlyList<Dinero> MontosRapidos,
    string? EncabezadoTicket,
    string? PieTicket,
    string? Impresora,
    int? AnchoPapelMm,
    int EscalaInterfaz,
    IReadOnlyList<UsuarioListaDto> Usuarios,
    EstadoRespaldoDto Respaldo,
    DisenoTicket DisenoTicket);

/// <summary>RF-67: lo que se guarda con "Guardar cambios" (D-85).</summary>
public sealed record AjustesNuevos(
    string NombreNegocio,
    decimal LimiteDescuento,
    int UmbralPorVencer,
    decimal MaximoKg,
    IReadOnlyList<Dinero> MontosRapidos,
    string? EncabezadoTicket,
    string? PieTicket);

/// <summary>RF-68, RNF-27: un apartado de la ventana "¿Qué datos guarda este programa?".</summary>
public sealed record ApartadoAyudaDto(string Titulo, IReadOnlyList<string> Puntos);

/// <summary>D-111: tarjeta Báscula de Ajustes.</summary>
public sealed record BasculaDto(string? Puerto, int Baudios, string? Comando, IReadOnlyList<string> Puertos);

public sealed record EstadoRespaldoDto(DateTime? UltimoAutomaticoLocal, DateTime? UltimoExternoLocal, bool HayDeHoy);

/// <summary>Ventana 12e "Respaldo guardado".</summary>
public sealed record RespaldoHechoDto(string Carpeta, string Archivo, DateTime FechaLocal, long Bytes);

/// <summary>Un respaldo que se puede restaurar (ventana 12f).</summary>
public sealed record RespaldoDisponibleDto(string Ruta, string Archivo, DateTime FechaLocal, long Bytes, bool EnEstaComputadora);

/// <summary>Categorías de los filtros de la bitácora (pantalla 12g).</summary>
public enum CategoriaBitacora
{
    Todo,
    Ventas,
    DescuentosYCancelaciones,
    CajaYGastos,
    Clientes,
    Precios,
    UsuariosYRespaldo,
}

/// <summary>Renglón de la bitácora (RF-04). Solo lectura: no hay forma de editarlo ni borrarlo (RNF-25).</summary>
public sealed record RegistroBitacoraDto(DateTime FechaLocal, string Usuario, string Accion, string Detalle, string? Autorizo, bool Rechazo);
