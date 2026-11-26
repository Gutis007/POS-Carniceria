using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.Aplicacion.Tests;

public class BitacoraServiceTests
{
    private sealed class RelojFijo(DateTime ahoraUtc) : IReloj
    {
        public DateTime AhoraUtc => ahoraUtc;

        public DateTime ALocal(DateTime utc) => utc.AddHours(-6);

        public DateTime AUtc(DateTime local) => local.AddHours(6);
    }

    private sealed class AlmacenEnLista : IAlmacenBitacora
    {
        public List<Bitacora> Registros { get; } = [];

        public void Agregar(Bitacora registro) => Registros.Add(registro);

        public Task<IReadOnlyList<Bitacora>> EntreAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyList<Bitacora>>(Registros.Where(r => r.FechaUtc >= desdeUtc && r.FechaUtc < hastaUtc).ToList());
    }

    [Fact]
    public void Registrar_TomaLaFechaDelRelojYElUsuarioDeLaSesion()
    {
        var ahora = new DateTime(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);
        var almacen = new AlmacenEnLista();
        var sesion = new SesionEnMemoria();
        sesion.Iniciar(usuarioId: 2, Rol.Cajero);

        new BitacoraService(almacen, new RelojFijo(ahora), sesion)
            .Registrar(AccionBitacora.DescuentoAutorizado, "T-0123, 15 %", autorizoId: 1);

        var registro = Assert.Single(almacen.Registros);
        Assert.Equal(ahora, registro.FechaUtc);
        Assert.Equal(2, registro.UsuarioId);
        Assert.Equal(1, registro.AutorizoId);
        Assert.Equal("Descuento autorizado", registro.Accion);
    }

    [Fact]
    public void BitacoraService_NoTieneMetodosParaEditarNiBorrar()
    {
        var publicos = typeof(BitacoraService).GetMethods().Where(m => m.DeclaringType == typeof(BitacoraService)).Select(m => m.Name);
        // RNF-25: solo agregar y leer (pantalla 12g); nada para editar ni borrar.
        Assert.Equal(["Registrar", "RegistrarSinUsuario"], publicos);
        Assert.Equal(["Agregar", "EntreAsync"], typeof(IAlmacenBitacora).GetMethods().Select(m => m.Name));
        Assert.DoesNotContain(typeof(ConsultaBitacoraService).GetMethods().Select(m => m.Name),
            n => n.Contains("Editar", StringComparison.Ordinal) || n.Contains("Borrar", StringComparison.Ordinal) || n.Contains("Eliminar", StringComparison.Ordinal));
    }
}
