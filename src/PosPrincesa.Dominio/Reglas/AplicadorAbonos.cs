using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public sealed record RepartoAbono(IReadOnlyList<(CuentaPorCobrar Cuenta, Dinero Monto)> Aplicaciones, Dinero SaldoAFavor);

public static class AplicadorAbonos
{
    // RN-18: primero el ticket con saldo más antiguo; lo que sobra pasa al siguiente.
    // D-11: lo que sobra después del último ticket queda como saldo a favor.
    public static Resultado<RepartoAbono> Repartir(Dinero monto, IEnumerable<CuentaPorCobrar> cuentasDelCliente)
    {
        if (!monto.EsPositivo)
        {
            return Resultado.Falla<RepartoAbono>("abono.no-positivo", "El abono debe ser mayor que $0.00.");
        }

        var pendientes = cuentasDelCliente
            .Where(c => c.Saldo.EsPositivo)
            .OrderBy(c => c.FechaVentaUtc)
            .ThenBy(c => c.FolioVenta.Numero);

        var aplicaciones = new List<(CuentaPorCobrar, Dinero)>();
        var restante = monto;
        foreach (var cuenta in pendientes)
        {
            if (!restante.EsPositivo)
            {
                break;
            }

            var aplicado = Dinero.Min(restante, cuenta.Saldo);
            aplicaciones.Add((cuenta, aplicado));
            restante -= aplicado;
        }

        return Resultado.Exito(new RepartoAbono(aplicaciones, restante));
    }
}
