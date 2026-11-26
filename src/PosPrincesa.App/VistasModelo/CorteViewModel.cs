using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.App.VistasModelo;

public enum EstadoCuadre
{
    SinContar,
    Cuadra,
    Falta,
    Sobra,
}

/// <summary>Pantalla 09 Corte de caja (RF-40, RN-10). Las cifras vienen de <see cref="CajaService"/>.</summary>
public sealed partial class CorteViewModel(IEjecutorServicios ejecutor, FlujoSesion flujo) : ObservableObject, ICargable
{
    /// <summary>D-38: el turno que otra persona dejó abierto y cuyo corte hace el Dueño; nulo para el turno propio.</summary>
    public int? TurnoAjenoId { get; init; }

    public bool EsTurnoAjeno => TurnoAjenoId is not null;

    public string TituloTurno => EsTurnoAjeno && Corte is not null ? $"Turno de {Corte.Turno.NombreUsuario}" : "Tu turno";

    public string NotaRegistro => EsTurnoAjeno
        ? "El corte queda registrado con tu nombre como quien lo cerró, la hora y la diferencia."
        : "El corte queda registrado con tu nombre, la hora y la diferencia.";

    public string NotaCierre => EsTurnoAjeno
        ? "Al cerrar este turno sigues en tu sesión y después abres el tuyo. Los retiros del dueño y otros ingresos se registran en Gastos."
        : "Al cerrar el turno se cierra tu sesión. Los retiros del dueño y otros ingresos se registran en Gastos.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoTurno), nameof(AbiertoPor), nameof(HoraApertura), nameof(TituloTurno))]
    private CorteDto? _corte;

    [ObservableProperty]
    private string _contadoTexto = string.Empty;

    [ObservableProperty]
    private string _diferenciaTexto = "—";

    [ObservableProperty]
    private EstadoCuadre _cuadre = EstadoCuadre.SinContar;

    [ObservableProperty]
    private string _textoCuadre = string.Empty;

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CerrarTurnoCommand))]
    private bool _ocupado;

    // D-24: el turno se identifica por su hora de apertura.
    public string TextoTurno => Corte is null
        ? string.Empty
        : $"{Corte.Turno.NombreUsuario} · abierta a las {Corte.Turno.AperturaLocal:HH:mm} con {Corte.Turno.FondoInicial}";

    public string AbiertoPor => Corte is null ? string.Empty : $"{Corte.Turno.NombreUsuario} ({UsuarioService.Texto(Corte.Turno.RolUsuario)})";

    public string HoraApertura => Corte is null ? string.Empty : $"{Corte.Turno.AperturaLocal:HH:mm}";

    public async Task CargarAsync()
    {
        try
        {
            var corte = await ejecutor.EjecutarAsync<CajaService, Resultado<CorteDto>>(c => c.CorteAsync(TurnoAjenoId));
            if (corte.EsFalla)
            {
                Mensaje = corte.MensajeError;
                return;
            }

            Corte = corte.Valor;
            ActualizarDiferencia();
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo leer el turno. ({error.Message})";
        }
    }

    partial void OnContadoTextoChanged(string value) => ActualizarDiferencia();

    private void ActualizarDiferencia()
    {
        if (Corte is null || !LectorDinero.Intentar(ContadoTexto, out var contado))
        {
            DiferenciaTexto = "—";
            Cuadre = EstadoCuadre.SinContar;
            TextoCuadre = string.Empty;
            return;
        }

        var diferencia = CajaService.Diferencia(contado, Corte.EfectivoEsperado);
        DiferenciaTexto = diferencia.ToString();
        (Cuadre, TextoCuadre) = diferencia switch
        {
            { EsCero: true } => (EstadoCuadre.Cuadra, "✓ Cuadra"),
            { EsNegativo: true } => (EstadoCuadre.Falta, $"Faltan {-diferencia}"),
            _ => (EstadoCuadre.Sobra, $"Sobran {diferencia}"),
        };
    }

    private bool PuedeCerrar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeCerrar))]
    private async Task CerrarTurnoAsync()
    {
        if (!LectorDinero.Intentar(ContadoTexto, out var contado))
        {
            Mensaje = "Escribe cuánto efectivo contaste, por ejemplo 5560.";
            return;
        }

        Ocupado = true;
        try
        {
            var motivo = Motivo;
            var turnoId = TurnoAjenoId;
            var cierre = await ejecutor.EjecutarAsync<CajaService, Resultado<CorteCerradoDto>>(c => c.CerrarTurnoAsync(contado, motivo, turnoId));
            if (cierre.EsFalla)
            {
                Mensaje = cierre.MensajeError;
                return;
            }

            var d = cierre.Valor.Diferencia;
            var resultado = d.EsCero ? "cuadró" : d.EsNegativo ? $"faltaron {-d}" : $"sobraron {d}";
            var aviso = $"Turno cerrado: {resultado}. Esperado {cierre.Valor.EfectivoEsperado}, contado {cierre.Valor.EfectivoContado}.";

            // D-99: el corte ya quedó guardado; si el respaldo falla solo se avisa.
            var respaldo = await ejecutor.EjecutarAsync<RespaldoService, Resultado<RespaldoInfo>>(r => r.DespuesDelCorteAsync());
            aviso += respaldo.EsExito
                ? " Respaldo hecho."
                : $" No se pudo hacer el respaldo; se hará al abrir el programa mañana. ({respaldo.MensajeError})";
            if (cierre.Valor.SesionCerrada)
            {
                await flujo.CerrarSesionAsync(aviso);
            }
            else
            {
                await flujo.PedirCajaAsync(aviso);
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo cerrar el turno. Inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    /// <summary>D-38: el Dueño decide no hacer el corte ajeno ahora y vuelve a elegir.</summary>
    [RelayCommand]
    private Task VolverAsync() => flujo.PedirCajaAsync();
}
