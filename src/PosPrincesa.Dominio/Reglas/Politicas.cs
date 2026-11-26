using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public sealed record EvaluacionCredito(Dinero SaldoResultante, bool RequiereAutorizacion);

public static class PoliticaCredito
{
    // RN-05
    public static Resultado ValidarCliente(Cliente? cliente)
    {
        if (cliente is null)
        {
            return Resultado.Falla("credito.sin-cliente", "Para vender a crédito elige un cliente registrado.");
        }

        return cliente.Activo
            ? Resultado.Exito()
            : Resultado.Falla("credito.cliente-de-baja", $"{cliente.Nombre} está dado de baja. Reactívalo o cobra de contado.");
    }

    /// <summary>RN-05 y RF-36: pasar el límite de crédito pide la autorización del Dueño.</summary>
    public static Resultado<EvaluacionCredito> Evaluar(Cliente? cliente, Dinero saldoActual, Dinero totalVenta)
    {
        var valido = ValidarCliente(cliente);
        if (valido.EsFalla)
        {
            return Resultado<EvaluacionCredito>.DesdeFalla(valido);
        }

        // D-11: el saldo a favor se descuenta de la nueva deuda.
        var deudaNueva = Dinero.Max(Dinero.Cero, totalVenta - cliente!.SaldoAFavor);
        var resultante = saldoActual + deudaNueva;
        return Resultado.Exito(new EvaluacionCredito(resultante, resultante > cliente.LimiteCredito));
    }
}

public static class PoliticaBajaCliente
{
    // RN-20
    public static Resultado Evaluar(Cliente cliente, Dinero saldoPendiente, int pedidosPendientes)
    {
        var errores = new List<ErrorDeDominio>();

        if (!cliente.Activo)
        {
            errores.Add(new("cliente.ya-de-baja", $"{cliente.Nombre} ya está dado de baja."));
        }

        if (!saldoPendiente.EsCero)
        {
            errores.Add(new("cliente.con-saldo", $"{cliente.Nombre} debe {saldoPendiente}. Registra sus abonos antes de darlo de baja."));
        }

        // RN-20 pide saldo $0.00: un saldo a favor (D-11) también lo impide.
        if (!cliente.SaldoAFavor.EsCero)
        {
            errores.Add(new("cliente.con-saldo-a-favor", $"{cliente.Nombre} tiene {cliente.SaldoAFavor} a su favor. Úsalo en una venta antes de darlo de baja."));
        }

        if (pedidosPendientes > 0)
        {
            var texto = pedidosPendientes == 1 ? "1 pedido pendiente" : $"{pedidosPendientes} pedidos pendientes";
            errores.Add(new("cliente.con-pedidos", $"{cliente.Nombre} tiene {texto}. Súrtelos o cancélalos antes de darlo de baja."));
        }

        return errores.Count == 0 ? Resultado.Exito() : Resultado.Falla(errores);
    }
}

public static class PoliticaCategoria
{
    // RN-21
    public static Resultado PuedeEliminarse(Categoria categoria, int productosEnLaCategoria) =>
        productosEnLaCategoria == 0
            ? Resultado.Exito()
            : Resultado.Falla(
                "categoria.con-productos",
                $"La categoría {categoria.Nombre} tiene {productosEnLaCategoria} producto(s). Muévelos a otra categoría antes de borrarla.");
}

public static class AjustadorPrecios
{
    // P-03: el ajuste por porcentaje solo cambia el precio normal. Positivo sube, negativo baja.
    public static Resultado<Dinero> AjustarPrecioNormal(Dinero precioNormal, decimal porcentajeConSigno)
    {
        if (porcentajeConSigno <= -100m)
        {
            return Resultado.Falla<Dinero>("ajuste.precio-cero", "El ajuste dejaría el precio en $0.00 o menos. Usa un porcentaje mayor que -100 %.");
        }

        return Resultado.Exito(new Dinero(precioNormal.Valor * (100m + porcentajeConSigno) / 100m));
    }
}

/// <summary>D-33 (Q-06): hay una sola caja y un solo cajón, así que solo puede haber un turno abierto a la vez.</summary>
public static class PoliticaCaja
{
    /// <param name="turnoAbierto">El turno abierto en la caja, de quien sea, o nulo.</param>
    /// <param name="nombreDeQuienLoTiene">Nombre del usuario dueño de ese turno.</param>
    /// <param name="aperturaLocal">Hora local en que se abrió ese turno.</param>
    public static Resultado PuedeAbrir(int usuarioId, TurnoCaja? turnoAbierto, string? nombreDeQuienLoTiene, DateTime aperturaLocal)
    {
        if (turnoAbierto is null)
        {
            return Resultado.Exito();
        }

        return turnoAbierto.UsuarioId == usuarioId
            ? Resultado.Falla("caja.ya-abierta", "Ya tienes un turno abierto. Haz su corte antes de abrir otro.")
            : Resultado.Falla(
                "caja.ocupada",
                $"{nombreDeQuienLoTiene} tiene un turno abierto desde las {aperturaLocal:HH:mm}. " +
                $"Para abrir la caja, {nombreDeQuienLoTiene} tiene que hacer su corte primero.");
    }
}
