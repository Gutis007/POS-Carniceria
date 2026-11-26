using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Dominio.Reglas;

/// <summary>
/// Las fechas que recibe son de hora local (America/Mexico_City). La capa de Aplicación convierte
/// desde UTC y obtiene "ahora" de IReloj.
/// </summary>
public static class ClasificadorPedido
{
    // RN-08
    public static ClasificacionPedido Clasificar(DateTime entregaLocal, DateTime ahoraLocal)
    {
        if (entregaLocal < ahoraLocal)
        {
            return ClasificacionPedido.Atrasado;
        }

        return entregaLocal.Date == ahoraLocal.Date ? ClasificacionPedido.Hoy : ClasificacionPedido.Proximo;
    }
}

public static class ClasificadorCuenta
{
    // RN-09: vencimiento = fecha de la venta + plazo del cliente.
    public static DateOnly CalcularVencimiento(DateOnly fechaVentaLocal, int plazoDias) =>
        fechaVentaLocal.AddDays(plazoDias);

    // RN-09 (D-12): con umbral 3, faltan 2, 1 o 0 días → Por vencer; al día siguiente del vencimiento → Vencida.
    public static EstadoCuenta Clasificar(DateOnly vencimiento, DateOnly hoyLocal, int umbralDias)
    {
        if (hoyLocal > vencimiento)
        {
            return EstadoCuenta.Vencida;
        }

        var diasQueFaltan = vencimiento.DayNumber - hoyLocal.DayNumber;
        return diasQueFaltan < umbralDias ? EstadoCuenta.PorVencer : EstadoCuenta.AlCorriente;
    }
}
