using System.Globalization;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Pantalla 12g Bitácora (RF-04): solo lectura y solo el Dueño. No hay métodos para editar ni borrar (RNF-25).
/// </summary>
public sealed class ConsultaBitacoraService(
    IAlmacenBitacora almacen,
    IRepositorioUsuarios usuarios,
    IExportador exportador,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    private const string SoloDueno = "Solo el dueño ve la bitácora.";

    // Pantalla 12g: a qué filtro pertenece cada acción (D-89).
    private static readonly IReadOnlyDictionary<string, CategoriaBitacora> Categorias = new Dictionary<string, CategoriaBitacora>
    {
        [AccionBitacora.VentaCobrada] = CategoriaBitacora.Ventas,
        [AccionBitacora.Abono] = CategoriaBitacora.Ventas,
        [AccionBitacora.PedidoCreado] = CategoriaBitacora.Ventas,
        [AccionBitacora.PedidoEditado] = CategoriaBitacora.Ventas,
        [AccionBitacora.FallaImpresion] = CategoriaBitacora.Ventas,
        [AccionBitacora.CreditoSobreLimite] = CategoriaBitacora.Ventas,
        [AccionBitacora.VentaCancelada] = CategoriaBitacora.DescuentosYCancelaciones,
        [AccionBitacora.VentaSinCobrarCancelada] = CategoriaBitacora.DescuentosYCancelaciones,
        [AccionBitacora.PedidoCancelado] = CategoriaBitacora.DescuentosYCancelaciones,
        [AccionBitacora.DescuentoAutorizado] = CategoriaBitacora.DescuentosYCancelaciones,
        [AccionBitacora.DescuentoRechazado] = CategoriaBitacora.DescuentosYCancelaciones,
        [AccionBitacora.AperturaCaja] = CategoriaBitacora.CajaYGastos,
        [AccionBitacora.CorteCaja] = CategoriaBitacora.CajaYGastos,
        [AccionBitacora.Gasto] = CategoriaBitacora.CajaYGastos,
        [AccionBitacora.RetiroDueno] = CategoriaBitacora.CajaYGastos,
        [AccionBitacora.OtroIngreso] = CategoriaBitacora.CajaYGastos,
        [AccionBitacora.CategoriaGasto] = CategoriaBitacora.CajaYGastos,
        [AccionBitacora.ClienteAlta] = CategoriaBitacora.Clientes,
        [AccionBitacora.ClienteEdicion] = CategoriaBitacora.Clientes,
        [AccionBitacora.ClienteBaja] = CategoriaBitacora.Clientes,
        [AccionBitacora.ClienteReactivacion] = CategoriaBitacora.Clientes,
        [AccionBitacora.CambioCredito] = CategoriaBitacora.Clientes,
        [AccionBitacora.PrecioEspecial] = CategoriaBitacora.Precios,
        [AccionBitacora.CambioPrecio] = CategoriaBitacora.Precios,
        [AccionBitacora.PrecioManual] = CategoriaBitacora.Precios,
        [AccionBitacora.CodigoBarras] = CategoriaBitacora.Precios,
        [AccionBitacora.InicioSesion] = CategoriaBitacora.UsuariosYRespaldo,
        [AccionBitacora.UsuarioCreado] = CategoriaBitacora.UsuariosYRespaldo,
        [AccionBitacora.UsuarioDesactivado] = CategoriaBitacora.UsuariosYRespaldo,
        [AccionBitacora.PinRestablecido] = CategoriaBitacora.UsuariosYRespaldo,
        [AccionBitacora.Respaldo] = CategoriaBitacora.UsuariosYRespaldo,
        [AccionBitacora.Restauracion] = CategoriaBitacora.UsuariosYRespaldo,
        [AccionBitacora.AjustesCambiados] = CategoriaBitacora.UsuariosYRespaldo,
    };

    /// <summary>Una acción que no está en la lista solo aparece con el filtro "Todo".</summary>
    public static CategoriaBitacora CategoriaDe(string accion) =>
        Categorias.TryGetValue(accion, out var categoria) ? categoria : CategoriaBitacora.Todo;

    public DateOnly Hoy() => reloj.HoyLocal;

    /// <summary>Nombres para el filtro "Usuario": todos, también los desactivados.</summary>
    public async Task<IReadOnlyList<UsuarioListaDto>> UsuariosAsync(CancellationToken cancelacion = default) =>
        (await usuarios.ListarTodosAsync(cancelacion)).Select(u => new UsuarioListaDto(u.Id, u.Nombre, u.Rol, u.Activo, u.Id == sesion.UsuarioId)).ToList();

    public async Task<Resultado<IReadOnlyList<RegistroBitacoraDto>>> ConsultarAsync(
        DateOnly dia, int? usuarioId, CategoriaBitacora categoria, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<IReadOnlyList<RegistroBitacoraDto>>("permiso.denegado", SoloDueno);
        }

        var nombres = (await usuarios.ListarTodosAsync(cancelacion)).ToDictionary(u => u.Id, u => u.Nombre);
        var desde = reloj.AUtc(dia.ToDateTime(TimeOnly.MinValue));
        var hasta = reloj.AUtc(dia.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var registros = (await almacen.EntreAsync(desde, hasta, cancelacion))
            .Where(b => usuarioId is null || b.UsuarioId == usuarioId)
            .Where(b => categoria == CategoriaBitacora.Todo || CategoriaDe(b.Accion) == categoria)
            .Select(b => new RegistroBitacoraDto(
                reloj.ALocal(b.FechaUtc),
                b.UsuarioId is { } u ? nombres.GetValueOrDefault(u, "—") : "Sistema",
                b.Accion,
                b.Detalle,
                b.AutorizoId is { } a ? nombres.GetValueOrDefault(a, "—") : null,
                b.Accion == AccionBitacora.DescuentoRechazado))
            .ToList();
        return Resultado.Exito<IReadOnlyList<RegistroBitacoraDto>>(registros);
    }

    /// <summary>Pantalla 12g "Exportar a Excel": lo que está filtrado.</summary>
    public async Task<Resultado> ExportarAsync(DateOnly dia, int? usuarioId, CategoriaBitacora categoria, string ruta, CancellationToken cancelacion = default)
    {
        var consulta = await ConsultarAsync(dia, usuarioId, categoria, cancelacion);
        if (consulta.EsFalla)
        {
            return consulta;
        }

        var tabla = new TablaReporte(
            $"Bitácora {dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
            ["Hora", "Usuario", "Acción", "Detalle", "Autorizó"],
            consulta.Valor.Select(r => (IReadOnlyList<object?>)[r.FechaLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture), r.Usuario, r.Accion, r.Detalle, r.Autorizo]).ToList());
        return await exportador.ReporteExcelAsync("Bitácora", [tabla], ruta, cancelacion);
    }

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.VerReportesBitacoraAjustesUsuariosRespaldo) == Acceso.Permitido;
}
