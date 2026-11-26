using Microsoft.EntityFrameworkCore;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Infraestructura.Datos.Semilla;

/// <summary>Datos que toda instalación necesita (D-20). Se aplica una sola vez.</summary>
public static class SemillaBase
{
    public static readonly string[] TiposCliente = ["Mostrador", "Taquería", "Fondita", "Cocina de eventos"];

    // RF-44
    public static readonly string[] CategoriasGasto =
    [
        "Compra de carne",
        "Sueldos",
        "Renta o cuota del local",
        "Servicios",
        "Hielo y refrigeración",
        "Empaques",
        "Mantenimiento",
        "Transporte",
        "Otros",
    ];

    /// <returns>true si la aplicó; false si la base ya tenía la semilla.</returns>
    public static async Task<bool> AplicarAsync(PosDbContext contexto, CancellationToken cancelacion = default)
    {
        if (await contexto.Configuracion.AnyAsync(cancelacion))
        {
            return false;
        }

        var configuracion = new Configuracion();
        contexto.Configuracion.Add(configuracion);
        contexto.ContadoresFolio.AddRange(new ContadorFolio(SerieFolio.Ticket), new ContadorFolio(SerieFolio.Pedido));

        // La migración FolioDeAbonos ya crea el contador A en bases nuevas (D-61).
        if (!await contexto.ContadoresFolio.AnyAsync(c => c.Serie == SerieFolio.Abono, cancelacion))
        {
            contexto.ContadoresFolio.Add(new ContadorFolio(SerieFolio.Abono));
        }

        // D-20: todos con lista propia vacía, es decir, a precio normal hasta que el Dueño los configure.
        foreach (var nombre in TiposCliente)
        {
            contexto.TiposCliente.Add(TipoCliente.Crear(nombre, ModoPrecio.ListaPropia).Valor);
        }

        foreach (var nombre in CategoriasGasto)
        {
            contexto.CategoriasGasto.Add(CategoriaGasto.Crear(nombre).Valor);
        }

        contexto.Usuarios.Add(Usuario.CrearDuenoInicial());

        await contexto.SaveChangesAsync(cancelacion);

        // D-51: cada venta empieza con el tipo Mostrador.
        configuracion.TipoClientePredeterminadoId = (await contexto.TiposCliente.SingleAsync(t => t.Nombre == TiposCliente[0], cancelacion)).Id;
        await contexto.SaveChangesAsync(cancelacion);
        return true;
    }
}

/// <summary>Plantilla de catálogo de Colima (RF-08, D-21). El Dueño la elige en su primer ingreso.</summary>
public static class PlantillaCatalogo
{
    public static readonly string[] Categorias = ["Res", "Cerdo", "Pollo", "Salchichonería", "Empaquetados"];

    public static readonly (string Nombre, string Categoria, UnidadVenta Unidad)[] Productos =
    [
        ("Bistec", "Res", UnidadVenta.Kilo),
        ("Chamorro", "Res", UnidadVenta.Kilo),
        ("Espinazo", "Res", UnidadVenta.Kilo),
        ("Pata", "Res", UnidadVenta.Kilo),
        ("Cecina", "Res", UnidadVenta.Kilo),
        ("Vísceras", "Res", UnidadVenta.Kilo),
        ("Molida", "Res", UnidadVenta.Kilo),
        ("Salchicha de pavo 500 g", "Salchichonería", UnidadVenta.Pieza),
    ];

    public static async Task<Resultado> AplicarAsync(PosDbContext contexto, CancellationToken cancelacion = default)
    {
        if (await contexto.Categorias.AnyAsync(cancelacion))
        {
            return Resultado.Falla("plantilla.catalogo-con-datos", "El catálogo ya tiene categorías. La plantilla solo se carga en un catálogo vacío.");
        }

        await using var transaccion = await contexto.Database.BeginTransactionAsync(cancelacion);

        var categorias = Categorias
            .Select((nombre, i) => Categoria.Crear(nombre, orden: i + 1).Valor)
            .ToList();
        contexto.Categorias.AddRange(categorias);
        await contexto.SaveChangesAsync(cancelacion);

        var idPorNombre = categorias.ToDictionary(c => c.Nombre, c => c.Id);
        foreach (var (nombre, categoria, unidad) in Productos)
        {
            contexto.Productos.Add(Producto.CrearSinPrecio(nombre, idPorNombre[categoria], unidad).Valor);
        }

        (await contexto.Configuracion.SingleAsync(cancelacion)).PlantillaUsada = true; // D-45

        await contexto.SaveChangesAsync(cancelacion);
        await transaccion.CommitAsync(cancelacion);
        return Resultado.Exito();
    }
}
