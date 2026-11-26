using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.App.VistasModelo;

public sealed class RegistroBitacoraViewModel(RegistroBitacoraDto registro)
{
    public string Hora => registro.FechaLocal.ToString("HH:mm", CultureInfo.InvariantCulture);

    public string Usuario => registro.Usuario;

    public string Accion => registro.Accion;

    public string Detalle => registro.Detalle;

    public string Autorizo => registro.Autorizo is { } a ? (registro.Rechazo ? $"{a} (rechazó)" : a) : "—";

    public bool Rechazo => registro.Rechazo;
}

public sealed record UsuarioFiltro(int? Id, string Nombre);

/// <summary>Pantalla 12g Bitácora (RF-04): solo lectura; no hay botones para editar ni borrar (RNF-25).</summary>
public sealed partial class BitacoraViewModel(IEjecutorServicios ejecutor, INavegacionService navegacion) : ObservableObject, ICargable
{
    private bool _cargando;

    public ObservableCollection<RegistroBitacoraViewModel> Registros { get; } = [];

    public ObservableCollection<UsuarioFiltro> Usuarios { get; } = [];

    public IReadOnlyList<OpcionViewModel> Categorias { get; } =
    [
        new("Todo", CategoriaBitacora.Todo) { Seleccionado = true },
        new("Ventas", CategoriaBitacora.Ventas),
        new("Descuentos y cancelaciones", CategoriaBitacora.DescuentosYCancelaciones),
        new("Caja y gastos", CategoriaBitacora.CajaYGastos),
        new("Clientes", CategoriaBitacora.Clientes),
        new("Precios", CategoriaBitacora.Precios),
        new("Usuarios y respaldo", CategoriaBitacora.UsuariosYRespaldo),
    ];

    /// <summary>Lo pide la vista: el cuadro "Guardar como" de Windows.</summary>
    public Func<string, string?>? PedirRuta { get; set; }

    [ObservableProperty] private DateTime? _fecha;
    [ObservableProperty] private UsuarioFiltro? _usuario;
    [ObservableProperty] private string _resumen = string.Empty;
    [ObservableProperty] private string? _mensaje;
    [ObservableProperty] private string? _aviso;

    public async Task CargarAsync()
    {
        _cargando = true;
        try
        {
            var hoy = await ejecutor.EjecutarAsync<ConsultaBitacoraService, DateOnly>(b => Task.FromResult(b.Hoy()));
            Fecha ??= hoy.ToDateTime(TimeOnly.MinValue);
            Usuarios.Clear();
            Usuarios.Add(new UsuarioFiltro(null, "Todos"));
            foreach (var u in await ejecutor.EjecutarAsync<ConsultaBitacoraService, IReadOnlyList<UsuarioListaDto>>(b => b.UsuariosAsync()))
            {
                Usuarios.Add(new UsuarioFiltro(u.Id, u.Nombre));
            }

            Usuario = Usuarios[0];
        }
        finally
        {
            _cargando = false;
        }

        await ConsultarAsync();
    }

    partial void OnFechaChanged(DateTime? value) => _ = ConsultarSiListoAsync();

    partial void OnUsuarioChanged(UsuarioFiltro? value) => _ = ConsultarSiListoAsync();

    private Task ConsultarSiListoAsync() => _cargando ? Task.CompletedTask : ConsultarAsync();

    private (DateOnly Dia, int? Usuario, CategoriaBitacora Categoria)? Filtros() =>
        Fecha is { } fecha
            ? (DateOnly.FromDateTime(fecha), Usuario?.Id, (CategoriaBitacora)Categorias.Single(c => c.Seleccionado).Valor!)
            : null;

    private async Task ConsultarAsync()
    {
        if (Filtros() is not { } f)
        {
            return;
        }

        var consulta = await ejecutor.EjecutarAsync<ConsultaBitacoraService, Resultado<IReadOnlyList<RegistroBitacoraDto>>>(b => b.ConsultarAsync(f.Dia, f.Usuario, f.Categoria));
        if (consulta.EsFalla)
        {
            Mensaje = consulta.MensajeError;
            return;
        }

        Mensaje = null;
        Registros.Clear();
        foreach (var r in consulta.Valor)
        {
            Registros.Add(new RegistroBitacoraViewModel(r));
        }

        Resumen = consulta.Valor.Count switch
        {
            0 => "No hay movimientos con estos filtros.",
            1 => "Mostrando 1 movimiento.",
            var n => $"Mostrando {n} movimientos.",
        } + " Se registran ventas, cancelaciones, descuentos, precios a mano, abonos, aperturas y cortes de caja, gastos, retiros, cambios de clientes, precios y usuarios, y respaldos.";
    }

    [RelayCommand]
    private async Task ElegirCategoriaAsync(OpcionViewModel opcion)
    {
        OpcionViewModel.Elegir(Categorias, opcion);
        await ConsultarAsync();
    }

    [RelayCommand]
    private async Task ExportarAsync()
    {
        if (Filtros() is not { } f || PedirRuta?.Invoke($"Bitácora {f.Dia:yyyy-MM-dd}.xlsx") is not { } ruta)
        {
            return;
        }

        var exportado = await ejecutor.EjecutarAsync<ConsultaBitacoraService, Resultado>(b => b.ExportarAsync(f.Dia, f.Usuario, f.Categoria, ruta));
        Mensaje = exportado.EsFalla ? exportado.MensajeError : null;
        Aviso = exportado.EsExito ? $"Excel guardado en {ruta}" : null;
    }

    [RelayCommand]
    private void Volver() => navegacion.IrA(Seccion.Ajustes);
}
