using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Aplicacion.Servicios;

/// <summary>
/// La venta que se está capturando en la única caja. Vive en memoria hasta que se cobra: entonces se
/// guarda en su propia transacción (RF-25). No hay ventas en espera (CLAUDE.md, sección 14).
/// </summary>
public sealed class CapturaVenta
{
    public Venta? Actual { get; set; }

    public string? NombreCliente { get; set; }

    public string? NombreTipoCliente { get; set; }

    /// <summary>RF-33: pedido que se está surtiendo con esta venta (folio y entrega, para el aviso).</summary>
    public (int Id, Folio Folio, DateTime EntregaLocal)? Pedido { get; set; }

    /// <summary>Última venta cobrada en esta caja y quién la cobró, para F9 Reimprimir (P-09).</summary>
    public (int VentaId, int UsuarioId)? UltimaCobrada { get; set; }

    public void Limpiar()
    {
        Actual = null;
        NombreCliente = null;
        NombreTipoCliente = null;
        Pedido = null;
    }
}
