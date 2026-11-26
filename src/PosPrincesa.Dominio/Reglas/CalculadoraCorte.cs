using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public sealed record MovimientosTurno(
    Dinero FondoInicial,
    Dinero VentasEfectivo,
    Dinero AbonosEfectivo,
    Dinero OtrosIngresos,
    Dinero GastosEfectivo,
    Dinero RetirosDueno);

public static class CalculadoraCorte
{
    // RN-10
    public static Dinero EfectivoEsperado(MovimientosTurno m) =>
        m.FondoInicial + m.VentasEfectivo + m.AbonosEfectivo + m.OtrosIngresos - m.GastosEfectivo - m.RetirosDueno;

    // RN-10: negativa = falta dinero; positiva = sobra.
    public static Dinero Diferencia(Dinero efectivoContado, Dinero efectivoEsperado) => efectivoContado - efectivoEsperado;

    /// <summary>Junta los movimientos de un turno. Solo cuenta lo cobrado en efectivo.</summary>
    public static MovimientosTurno Resumir(
        Dinero fondoInicial,
        IEnumerable<Venta> ventas,
        IEnumerable<Abono> abonos,
        IEnumerable<Gasto> gastos,
        IEnumerable<MovimientoEfectivo> movimientos)
    {
        var listaMovimientos = movimientos.ToList();

        // La venta cancelada no deja dinero; el efectivo de la venta es su total, no lo recibido (el cambio se devuelve).
        var ventasEfectivo = Dinero.Suma(ventas
            .Where(v => v.Estado == EstadoVenta.Cobrada && v.FormaPago == FormaPago.Efectivo)
            .Select(v => v.Total));

        var abonosEfectivo = Dinero.Suma(abonos.Where(a => a.FormaPago == FormaPago.Efectivo).Select(a => a.Monto));
        var gastosEfectivo = Dinero.Suma(gastos.Where(g => g.FormaPago == FormaPago.Efectivo).Select(g => g.Monto));

        // RN-14: los retiros del dueño se restan del efectivo, pero no son gastos.
        var otrosIngresos = Dinero.Suma(listaMovimientos.Where(m => m.Tipo == TipoMovimientoEfectivo.OtroIngreso).Select(m => m.Monto));
        var retiros = Dinero.Suma(listaMovimientos.Where(m => m.Tipo == TipoMovimientoEfectivo.RetiroDueno).Select(m => m.Monto));

        return new MovimientosTurno(fondoInicial, ventasEfectivo, abonosEfectivo, otrosIngresos, gastosEfectivo, retiros);
    }
}
