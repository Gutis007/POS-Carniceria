using System.Globalization;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Pantalla 12 Ajustes (RF-66, RF-67, D-77): negocio, logo, reglas, ticket e impresora. Solo el Dueño
/// (sección 7). Cada cambio queda en la bitácora con el valor anterior y el nuevo (D-91).
/// </summary>
public sealed class AjustesService(
    IRepositorioConfiguracion configuracion,
    IImpresoraTickets impresora,
    IUnidadDeTrabajo unidadDeTrabajo,
    UsuarioService usuarios,
    RespaldoService respaldos,
    BitacoraService bitacora,
    SesionEnMemoria sesion,
    IReloj reloj)
{
    private const string SoloDueno = "Solo el dueño cambia los ajustes.";

    /// <summary>D-85: hasta 2 MB, PNG o JPG.</summary>
    public const int TamanoMaximoLogo = 2 * 1024 * 1024;

    public static readonly IReadOnlyList<int> AnchosPapel = [58, 80];

    public async Task<Resultado<AjustesDto>> PantallaAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<AjustesDto>("permiso.denegado", SoloDueno);
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        return Resultado.Exito(new AjustesDto(
            c.NombreNegocio,
            c.Logo,
            c.LimiteDescuento.Valor,
            c.UmbralPorVencerDias,
            c.MaximoKgPorRenglon,
            c.MontosRapidos,
            c.EncabezadoTicket,
            c.PieTicket,
            c.Impresora,
            c.AnchoPapelMm,
            EscalaInterfaz.EsValida(c.EscalaInterfaz) ? c.EscalaInterfaz : EscalaInterfaz.Predeterminada,
            await usuarios.ListaAsync(cancelacion),
            await respaldos.EstadoAsync(cancelacion),
            c.DisenoTicket));
    }

    /// <summary>El logo de fondo se muestra a todos, también antes de iniciar sesión (RF-66).</summary>
    public async Task<byte[]?> LogoAsync(CancellationToken cancelacion = default) => (await configuracion.ObtenerAsync(cancelacion)).Logo;

    /// <summary>D-96: el tamaño de la interfaz aplica a todos, también antes de iniciar sesión.</summary>
    public async Task<int> EscalaAsync(CancellationToken cancelacion = default)
    {
        var escala = (await configuracion.ObtenerAsync(cancelacion)).EscalaInterfaz;
        return EscalaInterfaz.EsValida(escala) ? escala : EscalaInterfaz.Predeterminada;
    }

    /// <summary>D-96: solo el Dueño cambia el tamaño de la interfaz; queda en la bitácora (D-91).</summary>
    public async Task<Resultado> CambiarEscalaAsync(int porcentaje, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        if (!EscalaInterfaz.EsValida(porcentaje))
        {
            return Resultado.Falla(
                "ajustes.escala",
                $"Elige uno de los tamaños de la lista, de {EscalaInterfaz.Minima} % a {EscalaInterfaz.Maxima} %.");
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        if (c.EscalaInterfaz == porcentaje)
        {
            return Resultado.Exito();
        }

        bitacora.Registrar(AccionBitacora.AjustesCambiados, $"Tamaño de la pantalla: {c.EscalaInterfaz} % → {porcentaje} %");
        c.EscalaInterfaz = porcentaje;
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>RF-67 y D-43: un solo "Guardar cambios" para negocio, reglas, montos rápidos y ticket (D-85).</summary>
    public async Task<Resultado> GuardarAsync(AjustesNuevos datos, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        if (string.IsNullOrWhiteSpace(datos.NombreNegocio))
        {
            return Resultado.Falla("ajustes.nombre", "Escribe el nombre del negocio.");
        }

        var limite = Porcentaje.Crear(datos.LimiteDescuento);
        if (limite.EsFalla)
        {
            return Resultado.Falla("ajustes.limite", "El descuento máximo sin autorización va de 0 a 100 %.");
        }

        if (datos.UmbralPorVencer < 0)
        {
            return Resultado.Falla("ajustes.umbral", "Los días para avisar \"Por vencer\" no pueden ser negativos.");
        }

        // RN-12: kilos con 3 decimales como máximo.
        if (datos.MaximoKg <= 0m || decimal.Round(datos.MaximoKg, 3) != datos.MaximoKg)
        {
            return Resultado.Falla("ajustes.maximo-kg", "El máximo de kilos por renglón debe ser mayor que 0, con hasta 3 decimales.");
        }

        if (datos.MontosRapidos.Count != 3 || datos.MontosRapidos.Any(m => !m.EsPositivo))
        {
            return Resultado.Falla("ajustes.montos", "Los tres montos rápidos de \"Abrir caja\" deben ser mayores que $0.00.");
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        var antes = Describir(c.NombreNegocio, c.LimiteDescuento.Valor, c.UmbralPorVencerDias, c.MaximoKgPorRenglon, c.MontosRapidos, c.EncabezadoTicket, c.PieTicket);
        c.NombreNegocio = datos.NombreNegocio.Trim();
        c.LimiteDescuento = limite.Valor;
        c.UmbralPorVencerDias = datos.UmbralPorVencer;
        c.MaximoKgPorRenglon = datos.MaximoKg;
        c.MontoRapido1 = datos.MontosRapidos[0];
        c.MontoRapido2 = datos.MontosRapidos[1];
        c.MontoRapido3 = datos.MontosRapidos[2];
        c.EncabezadoTicket = Limpio(datos.EncabezadoTicket);
        c.PieTicket = Limpio(datos.PieTicket);
        var despues = Describir(c.NombreNegocio, c.LimiteDescuento.Valor, c.UmbralPorVencerDias, c.MaximoKgPorRenglon, c.MontosRapidos, c.EncabezadoTicket, c.PieTicket);
        var cambios = antes.Keys.Where(k => antes[k] != despues[k]).Select(k => $"{k}: {antes[k]} → {despues[k]}").ToList();
        if (cambios.Count > 0)
        {
            bitacora.Registrar(AccionBitacora.AjustesCambiados, string.Join(" · ", cambios));
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    private static Dictionary<string, string> Describir(
        string nombre, decimal limite, int umbral, decimal maximoKg, IReadOnlyList<Dinero> montos, string? encabezado, string? pie) => new()
    {
        ["Nombre del negocio"] = nombre,
        ["Descuento máximo"] = $"{limite.ToString("0.##", CultureInfo.InvariantCulture)} %",
        ["Por vencer"] = $"{umbral} días",
        ["Máximo por renglón"] = $"{maximoKg.ToString("0.###", CultureInfo.InvariantCulture)} kg",
        ["Montos rápidos"] = string.Join(", ", montos),
        ["Encabezado del ticket"] = encabezado ?? "(vacío)",
        ["Pie del ticket"] = pie ?? "(vacío)",
    };

    /// <summary>RF-66, D-85: PNG o JPG de hasta 2 MB; se revisa por su contenido, no por el nombre.</summary>
    public async Task<Resultado> CargarLogoAsync(byte[] imagen, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        if (imagen.Length > TamanoMaximoLogo)
        {
            return Resultado.Falla("ajustes.logo-grande", "La imagen pesa más de 2 MB. Elige una más ligera.");
        }

        if (!EsPng(imagen) && !EsJpg(imagen))
        {
            return Resultado.Falla("ajustes.logo-formato", "El logo debe ser una imagen PNG o JPG.");
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        bitacora.Registrar(AccionBitacora.AjustesCambiados, $"Logo: {(c.Logo is null ? "sin logo" : "otro logo")} → logo nuevo ({imagen.Length / 1024} KB)");
        c.Logo = imagen;
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    private static bool EsPng(byte[] b) => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;

    private static bool EsJpg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;

    // ============ Impresora (D-77, D-84) ============

    public async Task<Resultado<IReadOnlyList<string>>> ImpresorasAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla<IReadOnlyList<string>>("permiso.denegado", SoloDueno);
        }

        return Resultado.Exito(await impresora.ImpresorasInstaladasAsync(cancelacion));
    }

    /// <summary>D-77: impresora y ancho de papel. Sin impresora (null) no se imprime.</summary>
    public async Task<Resultado> ElegirImpresoraAsync(string? nombre, int? anchoMm, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        if (!string.IsNullOrWhiteSpace(nombre) && (anchoMm is not { } ancho || !AnchosPapel.Contains(ancho)))
        {
            return Resultado.Falla("ajustes.ancho", "Elige el ancho del papel: 58 u 80 mm. Viene en la caja o en la etiqueta de la impresora.");
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        var antes = c.Impresora is null ? "sin impresora" : $"{c.Impresora} ({c.AnchoPapelMm} mm)";
        c.Impresora = string.IsNullOrWhiteSpace(nombre) ? null : nombre;
        c.AnchoPapelMm = c.Impresora is null ? null : anchoMm;
        var despues = c.Impresora is null ? "sin impresora" : $"{c.Impresora} ({c.AnchoPapelMm} mm)";
        if (antes != despues)
        {
            bitacora.Registrar(AccionBitacora.AjustesCambiados, $"Impresora: {antes} → {despues}");
        }

        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    /// <summary>
    /// D-115: acomodo del ticket de venta (orden, datos que se imprimen, tamaño y alineación). Solo el Dueño;
    /// queda en la bitácora con el acomodo anterior y el nuevo (D-91).
    /// </summary>
    public async Task<Resultado> GuardarDisenoTicketAsync(DisenoTicket diseno, CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var valido = DisenoTicket.ConOrden(diseno, diseno.Orden);
        if (valido.EsFalla)
        {
            return valido;
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        if (c.DisenoTicket == diseno)
        {
            return Resultado.Exito();
        }

        bitacora.Registrar(AccionBitacora.AjustesCambiados, $"Acomodo del ticket: {c.DisenoTicket.Descripcion()} → {diseno.Descripcion()}");
        c.DisenoTicket = diseno;
        await unidadDeTrabajo.GuardarAsync(cancelacion);
        return Resultado.Exito();
    }

    public async Task<Resultado> ImprimirPruebaAsync(CancellationToken cancelacion = default)
    {
        if (!EsDueno())
        {
            return Resultado.Falla("permiso.denegado", SoloDueno);
        }

        var c = await configuracion.ObtenerAsync(cancelacion);
        var impreso = await impresora.ImprimirTextoAsync(
        [
            "Prueba de impresión",
            c.NombreNegocio,
            reloj.AhoraLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            $"Papel de {c.AnchoPapelMm} mm",
            "Acentos: á é í ó ú ñ ¿? ¡!",
            "Si lees esto, la impresora está lista.",
        ], cancelacion);
        return impreso.Errores.Any(e => e.Codigo == CodigosVenta.ImpresoraNoConfigurada)
            ? Resultado.Falla(CodigosVenta.ImpresoraNoConfigurada, "Primero elige la impresora con \"Buscar impresora\".")
            : impreso;
    }

    private static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private bool EsDueno() =>
        sesion.Rol is { } rol && PoliticaPermisos.Consultar(rol, Permiso.VerReportesBitacoraAjustesUsuariosRespaldo) == Acceso.Permitido;
}
