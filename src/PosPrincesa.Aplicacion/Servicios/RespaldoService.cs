using System.Globalization;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Respaldo y restauración (RF-65, RNF-17). Automático diario en esta computadora, sin borrar ninguno
/// (D-87); manual en la carpeta que elija el Dueño, por ejemplo una memoria USB (D-88).
/// </summary>
public sealed class RespaldoService(
    IAlmacenRespaldos almacen,
    IRepositorioConfiguracion configuracion,
    IRepositorioUsuarios usuarios,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    private const string SoloDueno = "Solo el dueño hace respaldos y restauraciones.";
    private const string Prefijo = "Respaldo_Princesa_";

    private string NombreArchivo(string sufijo = "") =>
        $"{Prefijo}{reloj.AhoraLocal.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture)}{sufijo}.db";

    /// <summary>
    /// D-87: al abrir la App, si todavía no hay respaldo automático de hoy, se hace uno. No se borra ninguno.
    /// Devuelve el respaldo hecho, o null si ya había uno de hoy.
    /// </summary>
    public async Task<Resultado<RespaldoInfo?>> AutomaticoDelDiaAsync(CancellationToken cancelacion = default)
    {
        var hoy = reloj.HoyLocal;
        var automaticos = await almacen.AutomaticosAsync(cancelacion);
        if (automaticos.Any(r => DateOnly.FromDateTime(reloj.ALocal(r.FechaUtc)) == hoy))
        {
            return Resultado.Exito<RespaldoInfo?>(null);
        }

        var hecho = await almacen.RespaldarAsync(almacen.CarpetaAutomaticos, NombreArchivo(), cancelacion);
        if (hecho.EsFalla)
        {
            return Resultado<RespaldoInfo?>.DesdeFalla(hecho);
        }

        bitacora.Registrar(AccionBitacora.Respaldo, $"Automático en esta computadora · {Path.GetFileName(hecho.Valor.Ruta)} · {Tamano(hecho.Valor.Bytes)}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito<RespaldoInfo?>(hecho.Valor);
    }

    /// <summary>
    /// D-99: al terminar un corte se hace un respaldo automático más en esta computadora, para que lo vendido
    /// en el turno no espere hasta que se vuelva a abrir la App. Lo hace quien cierra el turno, Dueño o Cajero.
    /// El sufijo "_corte" evita pisar el respaldo del día si cae en el mismo minuto.
    /// </summary>
    public async Task<Resultado<RespaldoInfo>> DespuesDelCorteAsync(CancellationToken cancelacion = default)
    {
        var hecho = await almacen.RespaldarAsync(almacen.CarpetaAutomaticos, NombreArchivo("_corte"), cancelacion);
        if (hecho.EsFalla)
        {
            return hecho;
        }

        bitacora.Registrar(AccionBitacora.Respaldo, $"Automático al hacer el corte · {Path.GetFileName(hecho.Valor.Ruta)} · {Tamano(hecho.Valor.Bytes)}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return hecho;
    }

    /// <summary>
    /// RF-68, RNF-27, D-103: qué datos se guardan, dónde y quién los ve, en lenguaje cotidiano. Se puede leer
    /// antes de iniciar sesión, es decir, antes de la primera captura. No promete ocultar información a ninguna
    /// autoridad; sí avisa que el archivo no está cifrado.
    /// </summary>
    public IReadOnlyList<ApartadoAyudaDto> QueDatosGuarda() =>
    [
        new("Qué se guarda",
        [
            "Las ventas: productos, cantidades, precios, descuentos, forma de pago, quién cobró y a qué hora.",
            "Los clientes de negocio: nombre, teléfono, nota, crédito, pedidos y abonos.",
            "Los gastos, con el proveedor y el número de comprobante si se anotan.",
            "Los turnos de caja: el fondo, lo que se contó en el corte y la diferencia.",
            "Los usuarios: nombre y si son dueño o cajero. El PIN se guarda protegido: nadie puede leerlo, ni el dueño.",
            "La bitácora: quién hizo qué y cuándo (cancelaciones, descuentos, cambios de precio y más). No se puede editar ni borrar.",
        ]),
        new("Dónde se guarda",
        [
            $"Solo en esta computadora, en el archivo {almacen.ArchivoDatos}.",
            $"Respaldos automáticos en {almacen.CarpetaAutomaticos}: uno cada día al abrir el programa y otro en cada corte. No se borran.",
            "Los respaldos que el dueño guarda en una memoria USB o un disco quedan donde él los ponga.",
            "El programa no se conecta a internet ni manda datos a ningún lado.",
        ]),
        new("Quién los ve",
        [
            "Los cajeros ven y capturan ventas, clientes, pedidos, abonos y gastos, y hacen el corte de su propio turno.",
            "Los cajeros no ven reportes, bitácora, ajustes, usuarios ni turnos anteriores.",
            "El dueño ve todo y es el único que cambia precios, crédito, usuarios y respaldos.",
        ]),
        new("Cuida la computadora",
        [
            "El archivo de datos no está cifrado: quien entre a Windows con la misma cuenta puede copiarlo.",
            "Ponle contraseña a la cuenta de Windows y guarda en un lugar seguro la memoria USB con los respaldos.",
        ]),
    ];

    public async Task<EstadoRespaldoDto> EstadoAsync(CancellationToken cancelacion = default)
    {
        var ultimo = (await almacen.AutomaticosAsync(cancelacion)).FirstOrDefault();
        var externo = (await configuracion.ObtenerAsync(cancelacion)).UltimoRespaldoExternoUtc;
        return new EstadoRespaldoDto(
            ultimo is null ? null : reloj.ALocal(ultimo.FechaUtc),
            externo is { } e ? reloj.ALocal(e) : null,
            ultimo is not null && DateOnly.FromDateTime(reloj.ALocal(ultimo.FechaUtc)) == reloj.HoyLocal);
    }

    /// <summary>Ventana 12e: respaldo en la carpeta elegida (D-88), revisado y en la bitácora.</summary>
    public async Task<Resultado<RespaldoHechoDto>> RespaldarEnAsync(string carpeta, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<RespaldoHechoDto>("permiso.denegado", SoloDueno);
        }

        if (string.Equals(Path.GetFullPath(carpeta).TrimEnd('\\', '/'), Path.GetFullPath(almacen.CarpetaAutomaticos).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
        {
            return Resultado.Falla<RespaldoHechoDto>("respaldo.misma-carpeta", "Esa es la carpeta de los respaldos automáticos. Elige la memoria USB o un disco externo.");
        }

        var hecho = await almacen.RespaldarAsync(carpeta, NombreArchivo(), cancelacion);
        if (hecho.EsFalla)
        {
            return Resultado<RespaldoHechoDto>.DesdeFalla(hecho);
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        c.UltimoRespaldoExternoUtc = hecho.Valor.FechaUtc;
        bitacora.Registrar(AccionBitacora.Respaldo, $"En {carpeta} · {Path.GetFileName(hecho.Valor.Ruta)} · {Tamano(hecho.Valor.Bytes)}");
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito(new RespaldoHechoDto(carpeta, Path.GetFileName(hecho.Valor.Ruta), reloj.ALocal(hecho.Valor.FechaUtc), hecho.Valor.Bytes));
    }

    /// <summary>Ventana 12f: los respaldos automáticos de esta computadora; otros se buscan con "Buscar archivo".</summary>
    public async Task<Resultado<IReadOnlyList<RespaldoDisponibleDto>>> DisponiblesAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<IReadOnlyList<RespaldoDisponibleDto>>("permiso.denegado", SoloDueno);
        }

        return Resultado.Exito<IReadOnlyList<RespaldoDisponibleDto>>((await almacen.AutomaticosAsync(cancelacion))
            .Select(r => Disponible(r, enEstaComputadora: true)).ToList());
    }

    public async Task<Resultado<RespaldoDisponibleDto>> RevisarArchivoAsync(string ruta, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<RespaldoDisponibleDto>("permiso.denegado", SoloDueno);
        }

        var revisado = await almacen.RevisarAsync(ruta, cancelacion);
        return revisado.EsFalla
            ? Resultado<RespaldoDisponibleDto>.DesdeFalla(revisado)
            : Resultado.Exito(Disponible(revisado.Valor, enEstaComputadora: false));
    }

    /// <summary>
    /// Ventana 12f (RF-65). Pide el PIN del dueño que tiene la sesión. PENDIENTE-CONFIRMAR (P-08): antes de
    /// restaurar se guarda un respaldo de lo actual. Después hay que volver a iniciar sesión (D-88).
    /// </summary>
    public async Task<Resultado<string>> RestaurarAsync(string ruta, string pinDueno, CancellationToken cancelacion = default)
    {
        if (!EsDueno() || sesion.UsuarioId is not { } duenoId)
        {
            return Resultado.Falla<string>("permiso.denegado", SoloDueno);
        }

        var dueno = await usuarios.ObtenerAsync(duenoId, cancelacion);
        if (dueno is null || !ProtectorPin.Verificar(pinDueno ?? string.Empty, dueno.HashPin))
        {
            return Resultado.Falla<string>("respaldo.pin-dueno", "El PIN del dueño no es correcto. Escríbelo de nuevo.");
        }

        var revisado = await almacen.RevisarAsync(ruta, cancelacion);
        if (revisado.EsFalla)
        {
            return Resultado<string>.DesdeFalla(revisado);
        }

        // P-08: copia de lo actual, por si el respaldo elegido no era el correcto.
        var antes = await almacen.RespaldarAsync(
            almacen.CarpetaAutomaticos, $"Antes_de_restaurar_{reloj.AhoraLocal.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture)}.db", cancelacion);
        if (antes.EsFalla)
        {
            return Resultado.Falla<string>("respaldo.antes", $"No se restauró nada: no se pudo guardar una copia de lo actual. ({antes.MensajeError})");
        }

        var restaurado = await almacen.RestaurarAsync(ruta, cancelacion);
        return restaurado.EsFalla ? Resultado<string>.DesdeFalla(restaurado) : Resultado.Exito(Path.GetFileName(antes.Valor.Ruta));
    }

    /// <summary>
    /// Se llama con una operación nueva, ya sobre los datos restaurados: así la restauración queda en su
    /// bitácora (sección 8). El usuario es quien la hizo; su Id puede no existir en el respaldo.
    /// </summary>
    public async Task RegistrarRestauracionAsync(string detalle, CancellationToken cancelacion = default)
    {
        bitacora.RegistrarSinUsuario(AccionBitacora.Restauracion, detalle);
        await unidadDeTrabajo.GuardarAsync(cancelacion);
    }

    private RespaldoDisponibleDto Disponible(RespaldoInfo r, bool enEstaComputadora) =>
        new(r.Ruta, Path.GetFileName(r.Ruta), reloj.ALocal(r.FechaUtc), r.Bytes, enEstaComputadora);

    public static string Tamano(long bytes) => bytes >= 1024 * 1024
        ? $"{(bytes / 1024m / 1024m).ToString("0.0", CultureInfo.InvariantCulture)} MB"
        : $"{Math.Max(1, bytes / 1024).ToString(CultureInfo.InvariantCulture)} KB";

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.VerReportesBitacoraAjustesUsuariosRespaldo) == Acceso.Permitido;
}
