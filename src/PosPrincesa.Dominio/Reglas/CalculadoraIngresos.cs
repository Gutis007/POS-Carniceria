using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public static class CalculadoraIngresos
{
    public const string LeyendaUtilidad = "Es una cifra aproximada: no sustituye a la contabilidad.";

    // RN-11: las ventas a crédito cuentan cuando se abonan. D-13: los otros ingresos no cuentan.
    public static Dinero Ingresos(IEnumerable<Venta> ventas, IEnumerable<Abono> abonos)
    {
        var ventasDeContado = ventas
            .Where(v => v.Estado == EstadoVenta.Cobrada && v.FormaPago != FormaPago.Credito)
            .Select(v => v.Total);

        return Dinero.Suma(ventasDeContado) + Dinero.Suma(abonos.Select(a => a.Monto));
    }

    public static Dinero Gastos(IEnumerable<Gasto> gastos) => Dinero.Suma(gastos.Select(g => g.Monto));

    // RN-15. RN-14: los retiros del dueño no entran aquí.
    public static Dinero UtilidadAproximada(Dinero ingresos, Dinero gastos) => ingresos - gastos;
}
