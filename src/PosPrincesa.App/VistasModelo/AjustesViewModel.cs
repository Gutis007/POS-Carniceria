using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.App.VistasModelo;

public sealed class UsuarioFilaViewModel(UsuarioListaDto usuario)
{
    public UsuarioListaDto Usuario { get; } = usuario;

    public string Nombre => Usuario.Nombre;

    public string Detalle => $"{UsuarioService.Texto(Usuario.Rol)} · {(Usuario.Activo ? "activo" : "desactivado")}";

    public bool EsYo => Usuario.EsYo;

    public bool PuedeAdministrar => !Usuario.EsYo && Usuario.Activo;

    public bool PuedeReactivar => !Usuario.Activo;
}

/// <summary>
/// Pantalla 12 Ajustes (RF-03, RF-65 a RF-68). Solo el Dueño; también lo validan los servicios.
/// </summary>
public sealed partial class AjustesViewModel(
    IEjecutorServicios ejecutor, IDialogoService dialogos, INavegacionService navegacion, FlujoSesion flujo) : ObservableObject, ICargable
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public ObservableCollection<UsuarioFilaViewModel> Usuarios { get; } = [];

    /// <summary>Los pide la vista: cuadros de Windows para elegir imagen, carpeta y archivo.</summary>
    public Func<string?>? PedirImagen { get; set; }

    public Func<string?>? PedirCarpeta { get; set; }

    public Func<string?>? PedirRespaldo { get; set; }

    [ObservableProperty] private string _nombreNegocio = string.Empty;
    [ObservableProperty] private string _limiteTexto = string.Empty;
    [ObservableProperty] private string _umbralTexto = string.Empty;
    [ObservableProperty] private string _maximoKgTexto = string.Empty;
    [ObservableProperty] private string _monto1Texto = string.Empty;
    [ObservableProperty] private string _monto2Texto = string.Empty;
    [ObservableProperty] private string _monto3Texto = string.Empty;
    [ObservableProperty] private string _encabezado = string.Empty;
    [ObservableProperty] private string _pie = string.Empty;
    [ObservableProperty] private string _textoImpresora = "Sin configurar";
    [ObservableProperty] private bool _hayImpresora;
    [ObservableProperty] private string _ultimoAutomatico = "Todavía no";
    [ObservableProperty] private string _ultimoExterno = "Nunca";
    [ObservableProperty] private byte[]? _logo;
    [ObservableProperty] private int _escala = EscalaInterfaz.Predeterminada;
    [ObservableProperty] private string? _mensaje;
    [ObservableProperty] private string? _aviso;

    private string? _impresora;
    private int? _anchoPapel;
    private DisenoTicket _disenoTicket = DisenoTicket.Predeterminado;
    private bool _cargandoEscala;

    // ============ Báscula (D-111) ============

    private const string SinBascula = "Sin báscula";

    public ObservableCollection<string> BasculaPuertos { get; } = [SinBascula];

    public IReadOnlyList<int> BasculaVelocidades { get; } = BasculaService.Velocidades;

    [ObservableProperty] private string _basculaPuerto = SinBascula;
    [ObservableProperty] private int _basculaVelocidad = 9600;
    [ObservableProperty] private string _basculaComando = string.Empty;
    [ObservableProperty] private string? _textoPruebaBascula;

    private async Task CargarBasculaAsync()
    {
        var bascula = await ejecutor.EjecutarAsync<BasculaService, Resultado<BasculaDto>>(b => b.PantallaAsync());
        if (bascula.EsFalla)
        {
            return;
        }

        var b = bascula.Valor;
        LlenarPuertos(b.Puertos, b.Puerto);
        BasculaPuerto = b.Puerto ?? SinBascula;
        BasculaVelocidad = b.Baudios;
        BasculaComando = b.Comando ?? string.Empty;
    }

    private void LlenarPuertos(IReadOnlyList<string> puertos, string? guardado)
    {
        var elegido = BasculaPuerto;
        BasculaPuertos.Clear();
        BasculaPuertos.Add(SinBascula);
        foreach (var puerto in puertos.Append(guardado).Append(elegido).OfType<string>().Where(p => p != SinBascula).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            BasculaPuertos.Add(puerto);
        }

        BasculaPuerto = BasculaPuertos.Contains(elegido) ? elegido : SinBascula;
    }

    private string? PuertoElegido => BasculaPuerto == SinBascula ? null : BasculaPuerto;

    [RelayCommand]
    private async Task BuscarPuertosAsync()
    {
        var bascula = await ejecutor.EjecutarAsync<BasculaService, Resultado<BasculaDto>>(b => b.PantallaAsync());
        if (bascula.EsExito)
        {
            LlenarPuertos(bascula.Valor.Puertos, null);
            TextoPruebaBascula = bascula.Valor.Puertos.Count == 0
                ? "Windows no ve ningún puerto serie. Conecta la báscula (o su adaptador USB-serie) y vuelve a buscar."
                : $"Puertos encontrados: {string.Join(", ", bascula.Valor.Puertos)}.";
        }
    }

    [RelayCommand]
    private async Task GuardarBasculaAsync()
    {
        var (puerto, velocidad, comando) = (PuertoElegido, BasculaVelocidad, BasculaComando);
        var guardado = await ejecutor.EjecutarAsync<BasculaService, Resultado>(b => b.GuardarAsync(puerto, velocidad, comando));
        Mensaje = guardado.EsFalla ? guardado.MensajeError : null;
        Aviso = guardado.EsExito ? (puerto is null ? "Sin báscula: los kilos se escriben al vender." : $"Báscula guardada en {puerto}.") : null;
    }

    [RelayCommand]
    private async Task ProbarBasculaAsync()
    {
        var (puerto, velocidad, comando) = (PuertoElegido, BasculaVelocidad, BasculaComando);
        TextoPruebaBascula = "Pesando…";
        var prueba = await ejecutor.EjecutarAsync<BasculaService, Resultado<LecturaPeso>>(b => b.ProbarAsync(puerto, velocidad, comando));
        TextoPruebaBascula = prueba.EsFalla ? prueba.MensajeError
            : prueba.Valor.Kilos is { } kilos ? $"La báscula marca {kilos:0.000} kg{(prueba.Valor.Estable ? " ✓" : " (todavía se mueve)")}. Si está bien, guárdala."
            : prueba.Valor.Problema;
    }

    /// <summary>D-96 y D-108: tamaños que puede elegir el Dueño; solo los que caben en este monitor.</summary>
    public IReadOnlyList<int> OpcionesEscala { get; } = EscalaPantalla.OpcionesQueCaben();

    public async Task CargarAsync()
    {
        try
        {
            var pantalla = await ejecutor.EjecutarAsync<AjustesService, Resultado<AjustesDto>>(a => a.PantallaAsync());
            if (pantalla.EsFalla)
            {
                Mensaje = pantalla.MensajeError;
                return;
            }

            var a = pantalla.Valor;
            NombreNegocio = a.NombreNegocio;
            LimiteTexto = a.LimiteDescuento.ToString("0.##", Invariante);
            UmbralTexto = a.UmbralPorVencer.ToString(Invariante);
            MaximoKgTexto = a.MaximoKg.ToString("0.###", Invariante);
            Monto1Texto = a.MontosRapidos[0].Valor.ToString("0.##", Invariante);
            Monto2Texto = a.MontosRapidos[1].Valor.ToString("0.##", Invariante);
            Monto3Texto = a.MontosRapidos[2].Valor.ToString("0.##", Invariante);
            Encabezado = a.EncabezadoTicket ?? string.Empty;
            Pie = a.PieTicket ?? string.Empty;
            Logo = a.Logo;
            _cargandoEscala = true;
            Escala = EscalaPantalla.ParaEstaPantalla(a.EscalaInterfaz);
            _cargandoEscala = false;
            _impresora = a.Impresora;
            _anchoPapel = a.AnchoPapelMm;
            _disenoTicket = a.DisenoTicket;
            HayImpresora = a.Impresora is not null;
            TextoImpresora = a.Impresora is { } i ? $"{i} · papel de {a.AnchoPapelMm} mm" : "Sin configurar";
            Usuarios.Clear();
            foreach (var u in a.Usuarios)
            {
                Usuarios.Add(new UsuarioFilaViewModel(u));
            }

            MostrarRespaldo(a.Respaldo);
            await CargarBasculaAsync();
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudieron leer los ajustes. ({error.Message})";
        }
    }

    private void MostrarRespaldo(EstadoRespaldoDto r)
    {
        UltimoAutomatico = r.UltimoAutomaticoLocal is { } auto ? (r.HayDeHoy ? $"Hoy, {auto:HH:mm} ✓" : Fecha(auto)) : "Todavía no";
        UltimoExterno = r.UltimoExternoLocal is { } externo ? Fecha(externo) : "Nunca";
    }

    private static string Fecha(DateTime fecha)
    {
        var texto = fecha.ToString("dddd d MMM, HH:mm", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
        return char.ToUpper(texto[0], Espanol) + texto[1..];
    }

    // ============ Negocio, reglas y ticket (RF-67) ============

    /// <summary>RF-68, RNF-27: la ventana completa de qué datos se guardan, dónde y quién los ve.</summary>
    [RelayCommand]
    private Task VerDatosGuardadosAsync() => flujo.MostrarDatosGuardadosAsync();

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (!decimal.TryParse(LimiteTexto.Replace("%", string.Empty, StringComparison.Ordinal).Trim(), NumberStyles.AllowDecimalPoint, Invariante, out var limite))
        {
            Mensaje = "Escribe el descuento máximo como número, por ejemplo 10.";
            return;
        }

        if (!int.TryParse(UmbralTexto.Trim(), NumberStyles.None, Invariante, out var umbral))
        {
            Mensaje = "Escribe los días de \"Por vencer\" como número entero, por ejemplo 3.";
            return;
        }

        if (!decimal.TryParse(MaximoKgTexto.Trim(), NumberStyles.AllowDecimalPoint, Invariante, out var maximo))
        {
            Mensaje = "Escribe el máximo de kilos como número, por ejemplo 100.";
            return;
        }

        var montos = new List<Dinero>();
        foreach (var texto in new[] { Monto1Texto, Monto2Texto, Monto3Texto })
        {
            if (!LectorDinero.Intentar(texto, out var monto))
            {
                Mensaje = "Escribe los montos rápidos en pesos, por ejemplo 500.";
                return;
            }

            montos.Add(monto);
        }

        var datos = new AjustesNuevos(NombreNegocio, limite, umbral, maximo, montos, Encabezado, Pie);
        var guardado = await ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.GuardarAsync(datos));
        Mensaje = guardado.EsFalla ? guardado.MensajeError : null;
        Aviso = guardado.EsExito ? "Cambios guardados. Las reglas nuevas aplican desde la siguiente venta." : null;
    }

    [RelayCommand]
    private async Task CargarLogoAsync()
    {
        if (PedirImagen?.Invoke() is not { } ruta)
        {
            return;
        }

        byte[] imagen;
        try
        {
            imagen = await File.ReadAllBytesAsync(ruta);
        }
        catch (IOException error)
        {
            Mensaje = $"No se pudo leer la imagen. ({error.Message})";
            return;
        }

        var cargado = await ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.CargarLogoAsync(imagen));
        if (cargado.EsFalla)
        {
            Mensaje = cargado.MensajeError;
            return;
        }

        Logo = imagen;
        LogoNegocio.Aplicar(imagen);
        Mensaje = null;
        Aviso = "Logo guardado. Ya se ve de fondo en todas las pantallas.";
    }

    // ============ Tamaño de la pantalla (D-96) ============

    // Se aplica en cuanto el Dueño elige otro tamaño, para que vea el resultado sin buscar "Guardar".
    partial void OnEscalaChanged(int value)
    {
        if (!_cargandoEscala)
        {
            _ = CambiarEscalaAsync(value);
        }
    }

    private async Task CambiarEscalaAsync(int porcentaje)
    {
        var cambio = await ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.CambiarEscalaAsync(porcentaje));
        if (cambio.EsFalla)
        {
            Mensaje = cambio.MensajeError;
            return;
        }

        EscalaPantalla.Aplicar(porcentaje);
        Mensaje = null;
        Aviso = $"Tamaño de la pantalla: {porcentaje} %.";
    }

    // ============ Impresora (D-77, D-84) ============

    [RelayCommand]
    private async Task BuscarImpresoraAsync()
    {
        var impresoras = await ejecutor.EjecutarAsync<AjustesService, Resultado<IReadOnlyList<string>>>(a => a.ImpresorasAsync());
        if (impresoras.EsFalla)
        {
            Mensaje = impresoras.MensajeError;
            return;
        }

        if (await dialogos.MostrarAsync(new ImpresoraDialogViewModel(ejecutor, impresoras.Valor, _impresora, _anchoPapel)))
        {
            Aviso = "Impresora guardada. Usa \"Imprimir prueba\" para revisarla.";
            await CargarAsync();
        }
    }

    /// <summary>D-115: ventana para acomodar el ticket, con vista previa de lo que está escrito en Ajustes.</summary>
    [RelayCommand]
    private async Task AcomodoTicketAsync()
    {
        var dialogo = new AcomodoTicketDialogViewModel(ejecutor, _disenoTicket, NombreNegocio, Encabezado, Pie, _anchoPapel);
        if (await dialogos.MostrarAsync(dialogo))
        {
            _disenoTicket = dialogo.Diseno;
            Mensaje = null;
            Aviso = "Acomodo del ticket guardado. La próxima venta ya sale así.";
        }
    }

    [RelayCommand]
    private async Task ImprimirPruebaAsync()
    {
        var impreso = await ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.ImprimirPruebaAsync());
        Mensaje = impreso.EsFalla ? impreso.MensajeError : null;
        Aviso = impreso.EsExito ? "Prueba enviada a la impresora." : null;
    }

    // ============ Usuarios (RF-03) ============

    [RelayCommand]
    private async Task NuevoUsuarioAsync()
    {
        if (await dialogos.MostrarAsync(new NuevoUsuarioDialogViewModel(ejecutor)))
        {
            Aviso = "Usuario creado. Ya puede iniciar sesión con su PIN.";
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task RestablecerPinAsync(UsuarioFilaViewModel fila)
    {
        if (await dialogos.MostrarAsync(new RestablecerPinDialogViewModel(ejecutor, fila.Usuario)))
        {
            Aviso = $"PIN de {fila.Nombre} restablecido. Dáselo en persona.";
        }
    }

    [RelayCommand]
    private async Task DesactivarAsync(UsuarioFilaViewModel fila)
    {
        if (await dialogos.MostrarAsync(new DesactivarUsuarioDialogViewModel(ejecutor, fila.Usuario)))
        {
            Aviso = $"{fila.Nombre} quedó desactivado.";
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task ReactivarAsync(UsuarioFilaViewModel fila)
    {
        var id = fila.Usuario.Id;
        var reactivado = await ejecutor.EjecutarAsync<UsuarioService, Resultado>(u => u.ReactivarAsync(id));
        Mensaje = reactivado.EsFalla ? reactivado.MensajeError : null;
        Aviso = reactivado.EsExito ? $"{fila.Nombre} puede volver a iniciar sesión con su PIN de antes." : null;
        await CargarAsync();
    }

    [RelayCommand]
    private async Task CambiarMiPinAsync()
    {
        if (await dialogos.MostrarAsync(new CambiarMiPinDialogViewModel(ejecutor)))
        {
            Aviso = "Tu PIN quedó cambiado.";
        }
    }

    // ============ Respaldo (RF-65) ============

    [RelayCommand]
    private async Task RespaldarAsync()
    {
        // D-88: siempre se elige la carpeta (memoria USB o disco externo).
        if (PedirCarpeta?.Invoke() is not { } carpeta)
        {
            return;
        }

        var hecho = await ejecutor.EjecutarAsync<RespaldoService, Resultado<RespaldoHechoDto>>(r => r.RespaldarEnAsync(carpeta));
        if (hecho.EsFalla)
        {
            Mensaje = hecho.MensajeError;
            return;
        }

        Mensaje = null;
        await dialogos.MostrarAsync(new RespaldoGuardadoDialogViewModel(hecho.Valor));
        await CargarAsync();
    }

    [RelayCommand]
    private async Task RestaurarAsync()
    {
        var disponibles = await ejecutor.EjecutarAsync<RespaldoService, Resultado<IReadOnlyList<RespaldoDisponibleDto>>>(r => r.DisponiblesAsync());
        if (disponibles.EsFalla)
        {
            Mensaje = disponibles.MensajeError;
            return;
        }

        var restaurado = await dialogos.MostrarAsync(new RestaurarDialogViewModel(ejecutor, disponibles.Valor, PedirRespaldo));
        if (restaurado is null)
        {
            return;
        }

        // Ya son otros datos: la restauración va a su bitácora y se vuelve a iniciar sesión (D-88).
        await ejecutor.EjecutarAsync<RespaldoService, bool>(async r =>
        {
            await r.RegistrarRestauracionAsync(restaurado.Detalle);
            return true;
        });
        LogoNegocio.Aplicar(await ejecutor.EjecutarAsync<AjustesService, byte[]?>(a => a.LogoAsync()));
        EscalaPantalla.Aplicar(await ejecutor.EjecutarAsync<AjustesService, int>(a => a.EscalaAsync()));
        await flujo.CerrarSesionAsync($"Se restauró el respaldo del {Fecha(restaurado.Fecha)}. Vuelve a iniciar sesión. Lo que había antes quedó guardado en {restaurado.CopiaAnterior}.");
    }

    [RelayCommand]
    private void VerBitacora() => navegacion.Mostrar(new BitacoraViewModel(ejecutor, navegacion));
}

// ============ 12b Nuevo usuario ============

public sealed partial class NuevoUsuarioDialogViewModel(IEjecutorServicios ejecutor) : DialogoViewModel<bool>
{
    public IReadOnlyList<OpcionViewModel> Roles { get; } =
    [
        new("Cajero", Rol.Cajero) { Seleccionado = true },
        new("Dueño", Rol.Dueno),
    ];

    [ObservableProperty] private string _nombre = string.Empty;
    [ObservableProperty] private string _pin = string.Empty;
    [ObservableProperty] private string _confirmacion = string.Empty;
    [ObservableProperty] private string? _mensaje;

    [RelayCommand]
    private void ElegirRol(OpcionViewModel rol) => OpcionViewModel.Elegir(Roles, rol);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var (nombre, rol, pin, confirmacion) = (Nombre, (Rol)Roles.Single(r => r.Seleccionado).Valor!, Pin, Confirmacion);
        var creado = await ejecutor.EjecutarAsync<UsuarioService, Resultado>(u => u.CrearAsync(nombre, rol, pin, confirmacion));
        if (creado.EsFalla)
        {
            Mensaje = creado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ 12c Restablecer PIN (P-06) ============

public sealed partial class RestablecerPinDialogViewModel(IEjecutorServicios ejecutor, UsuarioListaDto usuario) : DialogoViewModel<bool>
{
    public string Subtitulo => $"{usuario.Nombre} · {UsuarioService.Texto(usuario.Rol)}";

    public string EtiquetaPin => $"PIN nuevo para {usuario.Nombre} *";

    public string Nota => $"Dale el PIN nuevo a {usuario.Nombre} en persona. El PIN anterior deja de funcionar y el cambio queda en la bitácora.";

    [ObservableProperty] private string _pin = string.Empty;
    [ObservableProperty] private string _confirmacion = string.Empty;
    [ObservableProperty] private string _pinDueno = string.Empty;
    [ObservableProperty] private string? _mensaje;

    [RelayCommand]
    private async Task RestablecerAsync()
    {
        var (id, pin, confirmacion, dueno) = (usuario.Id, Pin, Confirmacion, PinDueno);
        var hecho = await ejecutor.EjecutarAsync<UsuarioService, Resultado>(u => u.RestablecerPinAsync(id, pin, confirmacion, dueno));
        if (hecho.EsFalla)
        {
            Mensaje = hecho.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ 12d Desactivar usuario (P-07) ============

public sealed partial class DesactivarUsuarioDialogViewModel(IEjecutorServicios ejecutor, UsuarioListaDto usuario) : DialogoViewModel<bool>
{
    public string Titulo => $"¿Desactivar a {usuario.Nombre}?";

    public string Subtitulo => UsuarioService.Texto(usuario.Rol);

    public string Texto => $"{usuario.Nombre} ya no podrá iniciar sesión. Sus ventas, cortes y movimientos se conservan con su nombre.";

    public string Nota => $"Si {usuario.Nombre} tiene un turno abierto, primero debe hacer su corte. Puedes volver a activarlo desde esta misma lista. El cambio queda en la bitácora.";

    public string TextoBoton => $"Desactivar a {usuario.Nombre}";

    [ObservableProperty] private string? _mensaje;

    [RelayCommand]
    private async Task DesactivarAsync()
    {
        var id = usuario.Id;
        var hecho = await ejecutor.EjecutarAsync<UsuarioService, Resultado>(u => u.DesactivarAsync(id));
        if (hecho.EsFalla)
        {
            Mensaje = hecho.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ Cambiar mi PIN (D-86) ============

public sealed partial class CambiarMiPinDialogViewModel(IEjecutorServicios ejecutor) : DialogoViewModel<bool>
{
    [ObservableProperty] private string _actual = string.Empty;
    [ObservableProperty] private string _pin = string.Empty;
    [ObservableProperty] private string _confirmacion = string.Empty;
    [ObservableProperty] private string? _mensaje;

    [RelayCommand]
    private async Task CambiarAsync()
    {
        var (actual, pin, confirmacion) = (Actual, Pin, Confirmacion);
        var hecho = await ejecutor.EjecutarAsync<UsuarioService, Resultado>(u => u.CambiarMiPinAsync(actual, pin, confirmacion));
        if (hecho.EsFalla)
        {
            Mensaje = hecho.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ Buscar impresora (D-77, D-84; no está en el prototipo) ============

public sealed partial class ImpresoraDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;

    public ImpresoraDialogViewModel(IEjecutorServicios ejecutor, IReadOnlyList<string> impresoras, string? actual, int? ancho)
    {
        _ejecutor = ejecutor;
        Impresoras = impresoras.Select(i => new OpcionViewModel(i, i) { Seleccionado = i == actual }).ToList();
        Anchos = AjustesService.AnchosPapel.Select(a => new OpcionViewModel($"{a} mm", a) { Seleccionado = a == ancho }).ToList();
    }

    public IReadOnlyList<OpcionViewModel> Impresoras { get; }

    public IReadOnlyList<OpcionViewModel> Anchos { get; }

    public bool SinImpresoras => Impresoras.Count == 0;

    [ObservableProperty] private string? _mensaje;

    [RelayCommand]
    private void ElegirImpresora(OpcionViewModel o) => OpcionViewModel.Elegir(Impresoras, o);

    [RelayCommand]
    private void ElegirAncho(OpcionViewModel o) => OpcionViewModel.Elegir(Anchos, o);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (Impresoras.FirstOrDefault(i => i.Seleccionado)?.Valor is not string nombre)
        {
            Mensaje = "Elige la impresora de tickets de la lista.";
            return;
        }

        var ancho = Anchos.FirstOrDefault(a => a.Seleccionado)?.Valor as int?;
        var guardado = await _ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.ElegirImpresoraAsync(nombre, ancho));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    /// <summary>D-77: sin impresora no se imprime.</summary>
    [RelayCommand]
    private async Task SinImpresoraAsync()
    {
        await _ejecutor.EjecutarAsync<AjustesService, Resultado>(a => a.ElegirImpresoraAsync(null, null));
        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ 12e Respaldo guardado ============

public sealed partial class RespaldoGuardadoDialogViewModel(RespaldoHechoDto respaldo) : DialogoViewModel<bool>
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public string Destino => respaldo.Carpeta;

    public string Archivo => respaldo.Archivo;

    public string Fecha
    {
        get
        {
            var texto = respaldo.FechaLocal.ToString("dddd d MMM yyyy, HH:mm", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
            return char.ToUpper(texto[0], Espanol) + texto[1..];
        }
    }

    public string Tamano => RespaldoService.Tamano(respaldo.Bytes);

    [RelayCommand]
    private void Listo() => Cerrar(true);
}

// ============ 12f Restaurar desde un respaldo (P-08) ============

public sealed record Restauracion(DateTime Fecha, string CopiaAnterior, string Detalle);

public sealed partial class RespaldoOpcionViewModel(RespaldoDisponibleDto respaldo) : ObservableObject
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public RespaldoDisponibleDto Respaldo { get; } = respaldo;

    public string Texto
    {
        get
        {
            var fecha = Respaldo.FechaLocal.ToString("dddd d MMM yyyy, HH:mm", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
            var donde = Respaldo.EnEstaComputadora ? "en esta computadora" : Path.GetDirectoryName(Respaldo.Ruta);
            return $"{char.ToUpper(fecha[0], Espanol)}{fecha[1..]} · {donde}";
        }
    }

    public string Tamano => RespaldoService.Tamano(Respaldo.Bytes);

    [ObservableProperty] private bool _seleccionado;
}

public sealed partial class RestaurarDialogViewModel : DialogoViewModel<Restauracion>
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");
    private readonly IEjecutorServicios _ejecutor;
    private readonly Func<string?>? _pedirArchivo;

    public RestaurarDialogViewModel(IEjecutorServicios ejecutor, IReadOnlyList<RespaldoDisponibleDto> disponibles, Func<string?>? pedirArchivo)
    {
        _ejecutor = ejecutor;
        _pedirArchivo = pedirArchivo;
        foreach (var d in disponibles.Take(10))
        {
            Respaldos.Add(new RespaldoOpcionViewModel(d));
        }
    }

    public ObservableCollection<RespaldoOpcionViewModel> Respaldos { get; } = [];

    [ObservableProperty] private string _pinDueno = string.Empty;
    [ObservableProperty] private string? _mensaje;
    [ObservableProperty] private string _advertencia = "Elige un respaldo de la lista o búscalo en la memoria USB.";

    private RespaldoOpcionViewModel? Elegido => Respaldos.FirstOrDefault(r => r.Seleccionado);

    [RelayCommand]
    private void Elegir(RespaldoOpcionViewModel opcion)
    {
        foreach (var r in Respaldos)
        {
            r.Seleccionado = r == opcion;
        }

        var fecha = opcion.Respaldo.FechaLocal.ToString("dddd d MMM", Espanol).Replace(".", string.Empty, StringComparison.Ordinal);
        Advertencia = $"Se reemplaza toda la información actual por la del respaldo elegido. Lo que se registró después del {fecha} se perderá. Antes de restaurar, el sistema guarda un respaldo de lo actual.";
    }

    [RelayCommand]
    private async Task BuscarArchivoAsync()
    {
        if (_pedirArchivo?.Invoke() is not { } ruta)
        {
            return;
        }

        var revisado = await _ejecutor.EjecutarAsync<RespaldoService, Resultado<RespaldoDisponibleDto>>(r => r.RevisarArchivoAsync(ruta));
        if (revisado.EsFalla)
        {
            Mensaje = revisado.MensajeError;
            return;
        }

        Mensaje = null;
        var opcion = new RespaldoOpcionViewModel(revisado.Valor);
        Respaldos.Insert(0, opcion);
        Elegir(opcion);
    }

    [RelayCommand]
    private async Task RestaurarAsync()
    {
        if (Elegido is not { } elegido)
        {
            Mensaje = "Elige el respaldo que quieres restaurar.";
            return;
        }

        var (ruta, pin) = (elegido.Respaldo.Ruta, PinDueno);
        var hecho = await _ejecutor.EjecutarAsync<RespaldoService, Resultado<string>>(r => r.RestaurarAsync(ruta, pin));
        if (hecho.EsFalla)
        {
            Mensaje = hecho.MensajeError;
            return;
        }

        Cerrar(new Restauracion(elegido.Respaldo.FechaLocal, hecho.Valor, $"{elegido.Respaldo.Archivo} ({elegido.Texto}). Copia de lo anterior: {hecho.Valor}"));
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(null);
}
