using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PosPrincesa.App.Navegacion;
using PosPrincesa.App.Vistas;
using PosPrincesa.App.VistasModelo;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Infraestructura;
using PosPrincesa.Infraestructura.Datos;

namespace PosPrincesa.App;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += AlOcurrirErrorNoPrevisto;

        // Contenedor único, construido al arrancar (CLAUDE.md, sección 2).
        _host = Host.CreateDefaultBuilder(e.Args)
            .ConfigureServices(RegistrarServicios)
            .Build();

        await _host.StartAsync();

        try
        {
            using var alcance = _host.Services.CreateScope();
            await alcance.ServiceProvider.GetRequiredService<InicializadorBaseDatos>().PrepararAsync();
        }
        catch (Exception error)
        {
            var rutas = _host.Services.GetRequiredService<RutasDatos>();
            MessageBox.Show(
                $"No se pudieron abrir los datos del negocio en {rutas.Carpeta}.\n\n" +
                "Cierra otras copias del programa y vuelve a abrirlo. Si sigue pasando, restaura el último respaldo.\n\n" +
                $"Detalle: {error.Message}",
                "Carnicería Princesa",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        await PrepararDiaAsync(_host.Services);
        _host.Services.GetRequiredService<FlujoSesion>().MostrarAcceso();
        var ventana = _host.Services.GetRequiredService<PrincipalView>();
        MainWindow = ventana;
        ventana.Show();
    }

    /// <summary>
    /// D-87: respaldo automático del día (si todavía no hay) y logo de fondo (RF-66). Una falla del respaldo
    /// no impide vender: se avisa y se sigue.
    /// </summary>
    private static async Task PrepararDiaAsync(IServiceProvider servicios)
    {
        try
        {
            using var alcance = servicios.CreateScope();
            var respaldo = await alcance.ServiceProvider.GetRequiredService<RespaldoService>().AutomaticoDelDiaAsync();
            if (respaldo.EsFalla)
            {
                MessageBox.Show(
                    $"No se pudo hacer el respaldo automático de hoy. Puedes seguir trabajando; haz un respaldo en memoria USB desde Ajustes.\n\nDetalle: {respaldo.MensajeError}",
                    "Carnicería Princesa", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(
                $"No se pudo hacer el respaldo automático de hoy. Puedes seguir trabajando.\n\nDetalle: {error.Message}",
                "Carnicería Princesa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        using var otro = servicios.CreateScope();
        var ajustes = otro.ServiceProvider.GetRequiredService<AjustesService>();
        LogoNegocio.Aplicar(await ajustes.LogoAsync());
        EscalaPantalla.Aplicar(await ajustes.EscalaAsync());
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        base.OnExit(e);
    }

    // Un error de programación en la pantalla no debe cerrar la caja de golpe. Lo ya cobrado está
    // guardado (cada operación es su propia transacción); se avisa y se sigue.
    private void AlOcurrirErrorNoPrevisto(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        MessageBox.Show(
            "Algo falló en la pantalla. Lo que ya estaba guardado no se perdió.\n\n" +
            "Si vuelve a pasar, cierra y abre el programa.\n\n" +
            $"Detalle: {e.Exception.Message}",
            "Carnicería Princesa",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static void RegistrarServicios(HostBuilderContext contexto, IServiceCollection servicios)
    {
        // D-29: "--carpetaDatos=<ruta>" usa otra carpeta de datos (pruebas o demostraciones).
        var carpetaDatos = contexto.Configuration["carpetaDatos"];
        servicios.AgregarInfraestructura(string.IsNullOrWhiteSpace(carpetaDatos) ? null : new RutasDatos(carpetaDatos));

        // Aplicación: la sesión es única en la computadora; los servicios van por operación (D-27).
        servicios.AddSingleton<SesionEnMemoria>();
        servicios.AddSingleton<ISesionActual>(s => s.GetRequiredService<SesionEnMemoria>());
        servicios.AddScoped<BitacoraService>();
        servicios.AddScoped<UsuarioService>();
        servicios.AddScoped<CajaService>();
        servicios.AddScoped<CatalogoService>();
        servicios.AddSingleton<CapturaVenta>();
        servicios.AddScoped<VentaService>();
        servicios.AddScoped<AutorizacionService>();
        servicios.AddScoped<ClienteService>();
        servicios.AddScoped<CuentasService>();
        servicios.AddScoped<PedidoService>();
        servicios.AddScoped<GastoService>();
        servicios.AddScoped<ReportesService>();
        servicios.AddScoped<RespaldoService>();
        servicios.AddScoped<AjustesService>();
        servicios.AddScoped<BasculaService>();
        servicios.AddScoped<ConsultaBitacoraService>();

        // Interfaz
        servicios.AddSingleton<IEjecutorServicios, EjecutorServicios>();
        servicios.AddSingleton<INavegacionService, NavegacionService>();
        servicios.AddSingleton<DialogoService>();
        servicios.AddSingleton<IDialogoService>(s => s.GetRequiredService<DialogoService>());
        servicios.AddSingleton<FlujoSesion>();

        // Secciones del menú. Transient: se vuelven a cargar cada vez que se entra.
        // Las que no se registren muestran el marcador "en construcción".
        // Singleton: al volver de un pedido o de un abono, Inicio muestra el aviso (se recarga al entrar).
        servicios.AddKeyedSingleton<object, InicioViewModel>(Seccion.Inicio);
        servicios.AddKeyedTransient<object, VentasViewModel>(Seccion.Ventas);

        // Singleton: al volver del abono o del estado de cuenta sigue marcado el mismo cliente (se recarga al entrar).
        servicios.AddKeyedSingleton<object, ClientesViewModel>(Seccion.Clientes);
        servicios.AddKeyedTransient<object, GastosViewModel>(Seccion.Gastos);
        servicios.AddKeyedTransient<object, CorteViewModel>(Seccion.Corte);
        servicios.AddKeyedTransient<object, ReportesViewModel>(Seccion.Reportes);
        servicios.AddKeyedTransient<object, AjustesViewModel>(Seccion.Ajustes);
        servicios.AddKeyedTransient<object, CatalogoViewModel>(Seccion.Catalogo);

        servicios.AddSingleton<PrincipalViewModel>();
        servicios.AddSingleton<PrincipalView>();
    }
}
