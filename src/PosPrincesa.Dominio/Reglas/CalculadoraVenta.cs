using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public static class CalculadoraVenta
{
    // RN-02: se multiplica con decimal exacto y se redondea una sola vez, al centavo.
    public static Dinero Importe(Cantidad cantidad, Dinero precioPorUnidad) =>
        new(cantidad.Valor * precioPorUnidad.Valor);

    public static Dinero Subtotal(IEnumerable<Dinero> importes) => Dinero.Suma(importes);

    // RN-03
    public static Dinero Total(IEnumerable<Dinero> importes, Dinero descuento) => Subtotal(importes) - descuento;

    /// <summary>Cambio de un pago en efectivo; negativo si el efectivo no alcanza.</summary>
    public static Dinero Cambio(Dinero total, Dinero recibido) => recibido - total;
}
