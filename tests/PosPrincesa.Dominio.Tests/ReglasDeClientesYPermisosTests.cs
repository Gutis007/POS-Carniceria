using PosPrincesa.Dominio.Entidades;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;
using static PosPrincesa.Dominio.Tests.Datos;

namespace PosPrincesa.Dominio.Tests;

public class ReglasDeClientesYPermisosTests
{
    // ---------- RN-17 ----------

    [Fact]
    public void RN17_CajeroVeSoloSuTurnoAbierto()
    {
        var turnoDeAna = TurnoCaja.Abrir(usuarioId: 2, P(500m), Ahora).Valor;

        Assert.True(PoliticaPermisos.PuedeVerTurno(Rol.Cajero, usuarioId: 2, turnoDeAna));
        Assert.False(PoliticaPermisos.PuedeVerTurno(Rol.Cajero, usuarioId: 3, turnoDeAna));

        turnoDeAna.Cerrar(P(500m), P(500m), null, Ahora);
        Assert.False(PoliticaPermisos.PuedeVerTurno(Rol.Cajero, usuarioId: 2, turnoDeAna));
    }

    [Fact]
    public void RN17_DuenoVeTodosLosTurnos()
    {
        var turno = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;
        turno.Cerrar(P(500m), P(500m), null, Ahora);
        Assert.True(PoliticaPermisos.PuedeVerTurno(Rol.Dueno, usuarioId: 1, turno));
    }

    [Fact]
    public void RN17_UnCajeroSoloCierraSuTurno()
    {
        var turnoDeAna = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;
        Assert.True(PoliticaPermisos.PuedeCerrarTurno(Rol.Cajero, 2, turnoDeAna));
        Assert.False(PoliticaPermisos.PuedeCerrarTurno(Rol.Cajero, 3, turnoDeAna));
    }

    [Fact]
    public void D38_DuenoPuedeCerrarElTurnoQueDejoAbiertoUnCajero()
    {
        var turnoDeAna = TurnoCaja.Abrir(2, P(500m), Ahora).Valor;
        Assert.True(PoliticaPermisos.PuedeCerrarTurno(Rol.Dueno, 1, turnoDeAna));

        turnoDeAna.Cerrar(P(500m), P(500m), null, Ahora);
        Assert.False(PoliticaPermisos.PuedeCerrarTurno(Rol.Dueno, 1, turnoDeAna));
    }

    // ---------- RN-20 ----------

    [Fact]
    public void RN20_ClienteConSaldo_NoSeDaDeBaja()
    {
        var cliente = Cliente();
        var resultado = cliente.DarDeBaja(P(2270m), pedidosPendientes: 0, 1, null, new DateTime(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc));
        Assert.True(resultado.EsFalla);
        Assert.Contains("$2,270.00", resultado.MensajeError);
        Assert.True(cliente.Activo);
    }

    [Fact]
    public void RN20_ClienteConPedidosPendientes_NoSeDaDeBaja()
    {
        Assert.True(Cliente().DarDeBaja(Dinero.Cero, pedidosPendientes: 1, 1, null, new DateTime(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc)).EsFalla);
    }

    [Fact]
    public void RN20_ClienteConSaldoAFavor_NoSeDaDeBaja()
    {
        var cliente = Cliente();
        var cuenta = CuentaACredito(cliente, 100m, 1, Ahora);
        Abono.Registrar(cliente, P(150m), FormaPago.Efectivo, 1, null, Ahora, [cuenta], new Folio(SerieFolio.Abono, 1));

        Assert.True(cliente.DarDeBaja(Dinero.Cero, 0, 1, null, new DateTime(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc)).EsFalla);
    }

    [Fact]
    public void RN20_ClienteSinSaldoNiPedidos_SeDaDeBajaYConservaSusDatos()
    {
        var cliente = Cliente();
        Assert.True(cliente.DarDeBaja(Dinero.Cero, 0, 1, null, new DateTime(2026, 11, 4, 14, 0, 0, DateTimeKind.Utc)).EsExito);
        Assert.False(cliente.Activo);
        Assert.Equal("Taquería Don Beto", cliente.Nombre);

        cliente.Reactivar();
        Assert.True(cliente.Activo);
    }

    // ---------- RN-21 ----------

    [Fact]
    public void RN21_CategoriaConProductos_NoSeElimina()
    {
        var res = Categoria.Crear("Res", 1).Valor;
        Assert.True(PoliticaCategoria.PuedeEliminarse(res, productosEnLaCategoria: 12).EsFalla);
        Assert.True(PoliticaCategoria.PuedeEliminarse(res, productosEnLaCategoria: 0).EsExito);
    }

    [Fact]
    public void RN21_ProductoTieneUnaSolaCategoria()
    {
        var producto = Producto.Crear("Chamorro", categoriaId: 1, UnidadVenta.Kilo, P(160m)).Valor;
        producto.MoverACategoria(2);
        Assert.Equal(2, producto.CategoriaId);
    }

    // ---------- RN-22 y tabla de permisos ----------

    [Fact]
    public void RN22_SoloElDuenoCambiaCreditoYPreciosEspeciales()
    {
        Assert.Equal(Acceso.Permitido, PoliticaPermisos.Consultar(Rol.Dueno, Permiso.CambiarCreditoYPreciosEspeciales));
        Assert.Equal(Acceso.Denegado, PoliticaPermisos.Consultar(Rol.Cajero, Permiso.CambiarCreditoYPreciosEspeciales));
    }

    [Theory]
    [InlineData(Permiso.DescuentoSobreLimite)]
    [InlineData(Permiso.CancelarVentaCobrada)]
    [InlineData(Permiso.PrecioManual)]
    [InlineData(Permiso.CreditoSobreLimite)]
    public void Permisos_AccionesSensibles_PidenPinDelDuenoATodos(Permiso permiso)
    {
        Assert.Equal(Acceso.RequierePinDueno, PoliticaPermisos.Consultar(Rol.Dueno, permiso));
        Assert.Equal(Acceso.RequierePinDueno, PoliticaPermisos.Consultar(Rol.Cajero, permiso));
    }

    [Fact]
    public void Permisos_CadaPermisoTieneRegla()
    {
        foreach (var permiso in Enum.GetValues<Permiso>())
        {
            foreach (var rol in Enum.GetValues<Rol>())
            {
                PoliticaPermisos.Consultar(rol, permiso);
            }
        }
    }
}
