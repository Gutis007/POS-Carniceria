using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Entidades;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// Punto único para escribir en la bitácora (CLAUDE.md, sección 8). Solo agrega el registro:
/// se guarda con la unidad de trabajo del caso de uso, junto con la acción que describe.
/// </summary>
public sealed class BitacoraService(IAlmacenBitacora almacen, IReloj reloj, ISesionActual sesion)
{
    /// <param name="accion">Una de las constantes de <see cref="AccionBitacora"/>.</param>
    /// <param name="detalle">Texto en lenguaje cotidiano, por ejemplo "T-0123, $883.25, efectivo".</param>
    /// <param name="autorizoId">Usuario que autorizó con su PIN, si la acción lo pidió.</param>
    public void Registrar(string accion, string detalle, int? autorizoId = null) =>
        almacen.Agregar(new Bitacora(reloj.AhoraUtc, sesion.UsuarioId, accion, detalle, autorizoId));

    /// <summary>Sin usuario: después de una restauración, quien la hizo puede no existir en los datos restaurados.</summary>
    public void RegistrarSinUsuario(string accion, string detalle) =>
        almacen.Agregar(new Bitacora(reloj.AhoraUtc, null, accion, detalle));
}

/// <summary>Acciones que se registran en la bitácora (CLAUDE.md, sección 8).</summary>
public static class AccionBitacora
{
    public const string InicioSesion = "Inicio de sesión";
    public const string AperturaCaja = "Apertura de caja";
    public const string CorteCaja = "Corte de caja";
    public const string VentaCobrada = "Venta cobrada";
    public const string VentaCancelada = "Venta cancelada";
    public const string DescuentoAutorizado = "Descuento autorizado";
    public const string DescuentoRechazado = "Descuento rechazado";
    public const string PrecioManual = "Precio manual";
    public const string CreditoSobreLimite = "Crédito sobre el límite";
    public const string VentaSinCobrarCancelada = "Venta sin cobrar cancelada";
    public const string Abono = "Abono";
    public const string CambioPrecio = "Cambio de precio";
    public const string ClienteAlta = "Cliente dado de alta";
    public const string ClienteEdicion = "Cliente editado";
    public const string ClienteBaja = "Cliente dado de baja";
    public const string ClienteReactivacion = "Cliente reactivado";
    public const string CambioCredito = "Cambio de límite o plazo";
    public const string PrecioEspecial = "Precio especial";
    public const string PedidoCreado = "Pedido creado";
    public const string PedidoEditado = "Pedido editado";
    public const string PedidoCancelado = "Pedido cancelado";
    public const string Gasto = "Gasto";
    public const string RetiroDueno = "Retiro del dueño";
    public const string OtroIngreso = "Otro ingreso";
    public const string UsuarioCreado = "Usuario creado";
    public const string UsuarioDesactivado = "Usuario desactivado";
    public const string PinRestablecido = "PIN restablecido";
    public const string Respaldo = "Respaldo";
    public const string Restauracion = "Restauración";
    public const string FallaImpresion = "Falla de impresión";
    public const string CategoriaGasto = "Categoría de gasto";
    public const string AjustesCambiados = "Ajustes cambiados";
    public const string CodigoBarras = "Código de barras";
}
