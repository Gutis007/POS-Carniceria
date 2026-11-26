using CommunityToolkit.Mvvm.ComponentModel;
using PosPrincesa.App.VistasModelo;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.App.Navegacion;

/// <summary>
/// Orden de entrada: Acceso → (primer ingreso del Dueño: plantilla de catálogo) → Abrir caja si no
/// hay turno abierto (RF-39) → Inicio. El corte cierra el turno y regresa a Acceso (RF-40).
/// Si otra persona dejó su turno abierto (D-33), el Cajero solo ve el aviso; el Dueño elige entre
/// hacer ese corte o entrar sin vender (D-38).
/// </summary>
public sealed partial class FlujoSesion(
    INavegacionService navegacion,
    IDialogoService dialogos,
    IEjecutorServicios ejecutor,
    IReloj reloj) : ObservableObject
{
    private SesionIniciadaDto? _sesion;

    [ObservableProperty]
    private bool _enSesion;

    /// <summary>Texto de la derecha del menú, por ejemplo "Cajero: Ana · Turno desde 08:00" (D-24).</summary>
    [ObservableProperty]
    private string _textoUsuario = string.Empty;

    /// <summary>RF-68, RNF-27: se abre desde el inicio de sesión (antes de capturar nada) y desde Ajustes.</summary>
    public async Task MostrarDatosGuardadosAsync()
    {
        var apartados = await ejecutor.EjecutarAsync<RespaldoService, IReadOnlyList<ApartadoAyudaDto>>(r => Task.FromResult(r.QueDatosGuarda()));
        await dialogos.MostrarAsync(new DatosGuardadosDialogViewModel(apartados));
    }

    public void MostrarAcceso(string? aviso = null)
    {
        _sesion = null;
        EnSesion = false;
        TextoUsuario = string.Empty;
        navegacion.Mostrar(new AccesoViewModel(ejecutor, reloj, this, aviso));
    }

    public async Task AlIniciarSesionAsync(SesionIniciadaDto sesion, bool primerIngreso)
    {
        _sesion = sesion;
        if (primerIngreso && await ejecutor.EjecutarAsync<CatalogoService, bool>(c => c.OfrecerPlantillaAsync()))
        {
            await dialogos.MostrarAsync(new PlantillaDialogViewModel(ejecutor));
        }

        if (sesion.TurnoAbierto is { } propio)
        {
            Entrar(propio);
            return;
        }

        await PedirCajaAsync();
    }

    /// <summary>
    /// Quien tiene la sesión no tiene turno: abre caja (RF-39) o, si otra persona tiene el turno
    /// abierto, sigue D-33 y D-38. También se usa después de que el Dueño cierra un turno ajeno.
    /// </summary>
    public async Task PedirCajaAsync(string? nota = null)
    {
        if (_sesion is not { } sesion)
        {
            MostrarAcceso();
            return;
        }

        EnSesion = false;
        TextoUsuario = string.Empty;

        var ajeno = await ejecutor.EjecutarAsync<CajaService, Resultado<TurnoDto?>>(c => c.TurnoAbiertoEnLaCajaAsync());
        if (ajeno.EsFalla)
        {
            await CerrarSesionAsync(ajeno.MensajeError);
            return;
        }

        string? bloqueo = null;
        if (ajeno.Valor is { } turnoAjeno)
        {
            if (sesion.Rol == Rol.Dueno)
            {
                await AtenderTurnoAjenoAsync(sesion, turnoAjeno);
                return;
            }

            var apertura = await ejecutor.EjecutarAsync<CajaService, Resultado>(c => c.VerificarAperturaAsync());
            bloqueo = apertura.EsFalla ? apertura.MensajeError : null;
        }

        var turno = await dialogos.MostrarAsync(new AbrirCajaDialogViewModel(ejecutor, sesion.Nombre, reloj.AhoraLocal, nota, bloqueo));
        if (turno is null)
        {
            await CerrarSesionAsync();
            return;
        }

        Entrar(turno);
    }

    private async Task AtenderTurnoAjenoAsync(SesionIniciadaDto sesion, TurnoDto turnoAjeno)
    {
        switch (await dialogos.MostrarAsync(new TurnoAjenoDialogViewModel(turnoAjeno)))
        {
            case EleccionTurnoAjeno.HacerCorte:
                // Sin menú: el Dueño termina este corte o vuelve a elegir.
                TextoUsuario = $"Dueño: {sesion.Nombre} · Corte del turno de {turnoAjeno.NombreUsuario}";
                navegacion.Mostrar(new CorteViewModel(ejecutor, this) { TurnoAjenoId = turnoAjeno.Id });
                break;

            case EleccionTurnoAjeno.EntrarSinVender:
                Entrar(null);
                break;

            default:
                await CerrarSesionAsync();
                break;
        }
    }

    // turno nulo: el Dueño entró sin vender porque otra persona tiene el turno abierto (D-38).
    private void Entrar(TurnoDto? turno)
    {
        var sesion = _sesion!;
        var rol = UsuarioService.Texto(sesion.Rol);
        TextoUsuario = turno is null
            ? $"{rol}: {sesion.Nombre} · Sin turno (no vende)"
            : $"{rol}: {sesion.Nombre} · Turno desde {turno.AperturaLocal:HH:mm}";
        EnSesion = true;
        navegacion.IrA(Seccion.Inicio);
    }

    public async Task CerrarSesionAsync(string? aviso = null)
    {
        await ejecutor.EjecutarAsync<UsuarioService, bool>(u =>
        {
            u.CerrarSesion();
            return Task.FromResult(true);
        });
        MostrarAcceso(aviso);
    }
}
