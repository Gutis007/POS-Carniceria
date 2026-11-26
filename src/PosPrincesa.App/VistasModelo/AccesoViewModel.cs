using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.App.VistasModelo;

public sealed partial class UsuarioOpcionViewModel(UsuarioAccesoDto usuario) : ObservableObject
{
    public UsuarioAccesoDto Usuario { get; } = usuario;

    public string Nombre => Usuario.Nombre;

    public string Rol => UsuarioService.Texto(Usuario.Rol);

    [ObservableProperty]
    private bool _seleccionado;
}

/// <summary>Pantalla 01 Acceso (RF-01). También crea el PIN del Dueño en su primer ingreso.</summary>
public sealed partial class AccesoViewModel : ObservableObject, ICargable
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    private readonly IEjecutorServicios _ejecutor;
    private readonly FlujoSesion _flujo;
    private string? _primerPin;

    public AccesoViewModel(IEjecutorServicios ejecutor, IReloj reloj, FlujoSesion flujo, string? aviso)
    {
        _ejecutor = ejecutor;
        _flujo = flujo;
        Aviso = aviso;
        var fecha = reloj.AhoraLocal.ToString("dddd d 'de' MMMM 'de' yyyy", Espanol);
        Fecha = char.ToUpper(fecha[0], Espanol) + fecha[1..];
    }

    public string Fecha { get; }

    /// <summary>Mensaje informativo al volver a esta pantalla, por ejemplo el resultado del corte.</summary>
    public string? Aviso { get; }

    public ObservableCollection<UsuarioOpcionViewModel> Usuarios { get; } = [];

    [ObservableProperty]
    private string _nombreNegocio = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Puntos))]
    private string _pin = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titulo), nameof(Instruccion), nameof(EtiquetaPin), nameof(TextoEntrar))]
    private UsuarioOpcionViewModel? _seleccionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaPin), nameof(TextoEntrar))]
    private bool _confirmandoPin;

    [ObservableProperty]
    private string? _mensaje;

    /// <summary>D-44: nombre que escribe el Dueño en su primer ingreso.</summary>
    [ObservableProperty]
    private string _nombreNuevo = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EntrarCommand))]
    private bool _ocupado;

    public bool CreandoPin => Seleccionado is { Usuario.TienePin: false };

    partial void OnNombreNuevoChanged(string value) => Mensaje = null;

    public string Titulo => CreandoPin ? "Crea tu PIN" : "Iniciar sesión";

    public string Instruccion => CreandoPin
        ? "Es tu primera vez. Escribe tu nombre y elige un PIN de 4 números; escríbelo dos veces."
        : "Elige tu usuario y escribe tu PIN de 4 números.";

    public string EtiquetaPin => Seleccionado is null
        ? "PIN"
        : CreandoPin
            ? ConfirmandoPin ? "Escribe otra vez tu nuevo PIN" : "Tu nuevo PIN"
            : $"PIN de {Seleccionado.Nombre}";

    public string TextoEntrar => CreandoPin && !ConfirmandoPin ? "Seguir" : "Entrar";

    /// <summary>Cuatro puntos: lleno si ya se escribió ese número.</summary>
    public IReadOnlyList<bool> Puntos => Enumerable.Range(0, ValidadorPin.Longitud).Select(i => i < Pin.Length).ToList();

    public async Task CargarAsync()
    {
        try
        {
            var datos = await _ejecutor.EjecutarAsync<UsuarioService, DatosAccesoDto>(u => u.DatosAccesoAsync());
            NombreNegocio = datos.NombreNegocio;
            Usuarios.Clear();
            foreach (var usuario in datos.Usuarios)
            {
                Usuarios.Add(new UsuarioOpcionViewModel(usuario));
            }

            if (Usuarios.Count == 1)
            {
                SeleccionarUsuario(Usuarios[0]);
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudieron leer los usuarios. Cierra y vuelve a abrir el programa. ({error.Message})";
        }
    }

    /// <summary>RF-68, RNF-27: antes de la primera captura se puede leer qué datos se guardan.</summary>
    [RelayCommand]
    private Task VerDatosGuardadosAsync() => _flujo.MostrarDatosGuardadosAsync();

    [RelayCommand]
    private void SeleccionarUsuario(UsuarioOpcionViewModel opcion) => Seleccionado = opcion;

    // D-95: el usuario se elige en la lista desplegable; al cambiarlo se empieza el PIN de cero.
    partial void OnSeleccionadoChanged(UsuarioOpcionViewModel? value)
    {
        foreach (var usuario in Usuarios)
        {
            usuario.Seleccionado = usuario == value;
        }

        ConfirmandoPin = false;
        _primerPin = null;
        Pin = string.Empty;
        Mensaje = null;
        NombreNuevo = string.Empty;
        OnPropertyChanged(nameof(CreandoPin));
    }

    [RelayCommand]
    private void Digito(string digito)
    {
        if (Pin.Length < ValidadorPin.Longitud && digito is [var c] && char.IsAsciiDigit(c))
        {
            Pin += digito;
            Mensaje = null;
        }
    }

    [RelayCommand]
    private void Borrar()
    {
        if (Pin.Length > 0)
        {
            Pin = Pin[..^1];
        }
    }

    private bool PuedeEntrar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeEntrar))]
    private async Task EntrarAsync()
    {
        if (Seleccionado is null)
        {
            Mensaje = "Elige tu usuario.";
            return;
        }

        if (ValidadorPin.Validar(Pin).EsFalla)
        {
            Mensaje = "Escribe los 4 números de tu PIN.";
            return;
        }

        Ocupado = true;
        try
        {
            var usuarioId = Seleccionado.Usuario.Id;
            if (CreandoPin)
            {
                if (string.IsNullOrWhiteSpace(NombreNuevo))
                {
                    Mensaje = "Escribe tu nombre.";
                    return;
                }

                if (!ConfirmandoPin)
                {
                    _primerPin = Pin;
                    Pin = string.Empty;
                    ConfirmandoPin = true;
                    return;
                }

                var (nombre, primero, confirmacion) = (NombreNuevo, _primerPin!, Pin);
                var creado = await _ejecutor.EjecutarAsync<UsuarioService, Resultado>(u => u.CrearPinInicialAsync(usuarioId, nombre, primero, confirmacion));
                if (creado.EsFalla)
                {
                    Mensaje = creado.MensajeError;
                    ReiniciarCreacion();
                    return;
                }

                await EntrarConPinAsync(usuarioId, primero, primerIngreso: true);
                return;
            }

            await EntrarConPinAsync(usuarioId, Pin, primerIngreso: false);
        }
        catch (Exception error)
        {
            Mensaje = $"Algo falló al entrar. Inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task EntrarConPinAsync(int usuarioId, string pin, bool primerIngreso)
    {
        var sesion = await _ejecutor.EjecutarAsync<UsuarioService, Resultado<SesionIniciadaDto>>(u => u.IniciarSesionAsync(usuarioId, pin));
        Pin = string.Empty;
        if (sesion.EsFalla)
        {
            Mensaje = sesion.MensajeError;
            return;
        }

        await _flujo.AlIniciarSesionAsync(sesion.Valor, primerIngreso);
    }

    private void ReiniciarCreacion()
    {
        _primerPin = null;
        Pin = string.Empty;
        ConfirmandoPin = false;
    }
}
