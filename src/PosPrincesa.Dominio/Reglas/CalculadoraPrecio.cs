using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.Dominio.Reglas;

public static class CalculadoraPrecio
{
    /// <summary>
    /// Precio por unidad (kilo o pieza) que se propone para un producto.
    /// </summary>
    /// <param name="precioNormal">Precio normal vigente del producto.</param>
    /// <param name="tipoCliente">Tipo de cliente de la venta o del cliente; null si no se eligió.</param>
    /// <param name="precioDeLista">Precio del producto en la lista propia del tipo, si existe.</param>
    /// <param name="precioEspecial">Precio especial del cliente para el producto, si existe.</param>
    // RN-01
    public static Dinero PrecioPorUnidad(
        Dinero precioNormal,
        TipoCliente? tipoCliente,
        Dinero? precioDeLista,
        Dinero? precioEspecial)
    {
        if (precioEspecial is { } especial)
        {
            return especial;
        }

        if (tipoCliente is not null)
        {
            switch (tipoCliente.ModoPrecio)
            {
                case ModoPrecio.ListaPropia when precioDeLista is { } deLista:
                    return deLista;

                // P-03: se calcula siempre sobre el precio normal vigente, así que se ajusta solo.
                case ModoPrecio.Porcentaje when tipoCliente.Porcentaje is { } porcentaje:
                    return new Dinero(precioNormal.Valor * (100m - porcentaje.Valor) / 100m);
            }
        }

        return precioNormal;
    }
}
