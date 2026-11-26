using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Dtos;

public sealed record UsuarioAccesoDto(int Id, string Nombre, Rol Rol, bool TienePin);

public sealed record DatosAccesoDto(string NombreNegocio, IReadOnlyList<UsuarioAccesoDto> Usuarios);

/// <summary>Turno con su hora de apertura ya en hora local (D-24: el turno se identifica por esa hora).</summary>
public sealed record TurnoDto(int Id, int UsuarioId, string NombreUsuario, Rol RolUsuario, DateTime AperturaLocal, Dinero FondoInicial);

public sealed record SesionIniciadaDto(int UsuarioId, string Nombre, Rol Rol, TurnoDto? TurnoAbierto);

/// <summary>Datos de la pantalla Corte (RN-10). Lo que no entra a la caja solo se informa.</summary>
public sealed record CorteDto(
    TurnoDto Turno,
    Dinero FondoInicial,
    Dinero VentasEfectivo,
    Dinero AbonosEfectivo,
    Dinero OtrosIngresos,
    Dinero GastosEfectivo,
    Dinero RetirosDueno,
    Dinero EfectivoEsperado,
    Dinero VentasTarjeta,
    Dinero VentasTransferencia,
    Dinero VentasCredito);

/// <param name="SesionCerrada">Falso cuando el Dueño cerró el turno de otra persona (D-38): su sesión sigue.</param>
public sealed record CorteCerradoDto(Dinero EfectivoEsperado, Dinero EfectivoContado, Dinero Diferencia, bool SesionCerrada);
