using Microsoft.EntityFrameworkCore;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Valores;
using PosPrincesa.Infraestructura.Datos.Semilla;

namespace PosPrincesa.Infraestructura.Tests;

public sealed class SemillaTests : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task D20_SemillaBase_CreaLoNecesario_UnaSolaVez()
    {
        await using (var contexto = _base.NuevoContexto())
        {
            Assert.True(await SemillaBase.AplicarAsync(contexto));
            Assert.False(await SemillaBase.AplicarAsync(contexto));
        }

        await using var leer = _base.NuevoContexto();

        var tipos = await leer.TiposCliente.ToListAsync();
        Assert.Equal(["Mostrador", "Taquería", "Fondita", "Cocina de eventos"], tipos.Select(t => t.Nombre));
        Assert.All(tipos, t => Assert.Equal(ModoPrecio.ListaPropia, t.ModoPrecio));
        Assert.Empty(await leer.PreciosLista.ToListAsync());

        Assert.Equal(9, await leer.CategoriasGasto.CountAsync());

        var dueno = await leer.Usuarios.SingleAsync();
        Assert.Equal(Rol.Dueno, dueno.Rol);
        Assert.False(dueno.TienePin);

        Assert.Equal(3, await leer.ContadoresFolio.CountAsync()); // T, P y A (D-61)

        var configuracion = await leer.Configuracion.SingleAsync();
        Assert.Equal(Porcentaje.De(10m), configuracion.LimiteDescuento);
        Assert.Equal(3, configuracion.UmbralPorVencerDias);
        Assert.Equal(100m, configuracion.MaximoKgPorRenglon);
        Assert.Equal([Dinero.Pesos(500m), Dinero.Pesos(1000m), Dinero.Pesos(1500m)], configuracion.MontosRapidos); // D-43
        Assert.False(configuracion.PlantillaUsada);
        Assert.Equal(tipos.Single(t => t.Nombre == "Mostrador").Id, configuracion.TipoClientePredeterminadoId); // D-51

        // La plantilla de catálogo no se carga sola (D-21).
        Assert.Empty(await leer.Categorias.ToListAsync());
    }

    [Fact]
    public async Task D21_PlantillaCatalogo_TraeProductosSinPrecioYDesactivados()
    {
        await using (var contexto = _base.NuevoContexto())
        {
            await SemillaBase.AplicarAsync(contexto); // La plantilla siempre llega después de la semilla.
            Assert.True((await PlantillaCatalogo.AplicarAsync(contexto)).EsExito);
            Assert.True((await PlantillaCatalogo.AplicarAsync(contexto)).EsFalla);
        }

        await using var leer = _base.NuevoContexto();
        var categorias = await leer.Categorias.OrderBy(c => c.Orden).ToListAsync();
        Assert.Equal(["Res", "Cerdo", "Pollo", "Salchichonería", "Empaquetados"], categorias.Select(c => c.Nombre));

        var productos = await leer.Productos.ToListAsync();
        Assert.Equal(8, productos.Count);
        Assert.All(productos, p => Assert.False(p.Activo));
        Assert.All(productos, p => Assert.False(p.TienePrecio));

        var salchicha = productos.Single(p => p.Nombre.StartsWith("Salchicha"));
        Assert.Equal(UnidadVenta.Pieza, salchicha.Unidad);
        Assert.Equal(categorias.Single(c => c.Nombre == "Salchichonería").Id, salchicha.CategoriaId);
    }

    [Fact]
    public async Task D45_PlantillaCatalogo_QuedaAnotadaEnLaConfiguracion()
    {
        await using (var contexto = _base.NuevoContexto())
        {
            await SemillaBase.AplicarAsync(contexto);
            Assert.True((await PlantillaCatalogo.AplicarAsync(contexto)).EsExito);
        }

        await using var leer = _base.NuevoContexto();
        Assert.True((await leer.Configuracion.SingleAsync()).PlantillaUsada);
    }
}
