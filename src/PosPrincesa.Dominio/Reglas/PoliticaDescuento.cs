using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

/// <summary>Descuento que pide el usuario: por porcentaje o por monto, siempre con motivo (RF-19).</summary>
public sealed record SolicitudDescuento(TipoDescuento Tipo, decimal Valor, string Motivo);

public sealed record EvaluacionDescuento(Dinero Monto, string Motivo, bool RequiereAutorizacion);

public static class PoliticaDescuento
{
    // RN-04
    public static Resultado<EvaluacionDescuento> Evaluar(Dinero subtotal, SolicitudDescuento solicitud, Porcentaje limite)
    {
        if (string.IsNullOrWhiteSpace(solicitud.Motivo))
        {
            return Resultado.Falla<EvaluacionDescuento>("descuento.sin-motivo", "Escribe el motivo del descuento.");
        }

        if (!subtotal.EsPositivo)
        {
            return Resultado.Falla<EvaluacionDescuento>("descuento.venta-vacia", "Agrega productos a la venta antes de hacer un descuento.");
        }

        if (solicitud.Valor <= 0m)
        {
            return Resultado.Falla<EvaluacionDescuento>("descuento.no-positivo", "El descuento debe ser mayor que 0.");
        }

        Dinero monto;
        bool sobreLimite;
        if (solicitud.Tipo == TipoDescuento.Porcentaje)
        {
            var porcentaje = Porcentaje.Crear(solicitud.Valor);
            if (porcentaje.EsFalla)
            {
                return Resultado<EvaluacionDescuento>.DesdeFalla(porcentaje);
            }

            monto = porcentaje.Valor.De(subtotal);
            sobreLimite = porcentaje.Valor > limite;
        }
        else
        {
            if (decimal.Round(solicitud.Valor, 2) != solicitud.Valor)
            {
                return Resultado.Falla<EvaluacionDescuento>("descuento.centavos", "Escribe el descuento en pesos con 2 decimales como máximo.");
            }

            monto = new Dinero(solicitud.Valor);
            if (monto > subtotal)
            {
                return Resultado.Falla<EvaluacionDescuento>(
                    "descuento.mayor-que-venta",
                    $"El descuento de {monto} es mayor que la venta de {subtotal}.");
            }

            // Se compara sin redondear: monto / subtotal > límite.
            sobreLimite = monto.Valor * 100m > subtotal.Valor * limite.Valor;
        }

        return Resultado.Exito(new EvaluacionDescuento(monto, solicitud.Motivo.Trim(), sobreLimite));
    }
}
