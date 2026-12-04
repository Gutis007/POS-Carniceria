using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Infraestructura.Impresion;

/// <summary>
/// Impresora térmica USB con ESC/POS (D-71, D-84). Usa la impresora y el ancho elegidos en Ajustes (D-77);
/// sin impresora elegida no imprime y lo dice con su código, para que la venta no lo trate como falla (RF-28).
/// No se ha probado con una impresora real (Q-34).
/// </summary>
public sealed class ImpresoraEscPos(IRepositorioConfiguracion configuracion, IColaImpresion cola) : IImpresoraTickets
{
    public Task<Resultado> ImprimirAsync(Ticket ticket, CancellationToken cancelacion = default) =>
        EnviarAsync($"Ticket {ticket.Folio}", (ancho, diseno) => TicketEscPos.Ticket(ticket, ancho, diseno), cancelacion);

    public Task<Resultado> ImprimirTextoAsync(IReadOnlyList<string> lineas, CancellationToken cancelacion = default) =>
        EnviarAsync(lineas.Count > 0 ? lineas[0] : "Texto", (ancho, _) => TicketEscPos.Texto(lineas, ancho), cancelacion);

    public Task<IReadOnlyList<string>> ImpresorasInstaladasAsync(CancellationToken cancelacion = default) =>
        Task.Run(cola.Impresoras, cancelacion);

    private async Task<Resultado> EnviarAsync(string documento, Func<int, DisenoTicket, byte[]> armar, CancellationToken cancelacion)
    {
        var c = await configuracion.ObtenerAsync(cancelacion);
        if (c.Impresora is not { } impresora || c.AnchoPapelMm is not { } ancho)
        {
            return Resultado.Falla(CodigosVenta.ImpresoraNoConfigurada, "No hay impresora configurada.");
        }

        return await Task.Run(() =>
        {
            try
            {
                if (cola.Problema(impresora) is { } problema)
                {
                    return Resultado.Falla("impresora.no-lista", problema);
                }

                cola.Enviar(impresora, documento, armar(ancho, c.DisenoTicket));
                return Resultado.Exito();
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException)
            {
                return Resultado.Falla("impresora.error", $"La impresora no respondió. ({error.Message})");
            }
        }, cancelacion);
    }
}
