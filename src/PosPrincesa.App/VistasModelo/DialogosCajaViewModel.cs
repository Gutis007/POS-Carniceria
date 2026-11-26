using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.App.VistasModelo;

/// <summary>Ventana 01b Abrir caja (RF-39). Devuelve el turno abierto, o null si eligió cerrar sesión.</summary>
public sealed partial class AbrirCajaDialogViewModel : DialogoViewModel<TurnoDto>, ICargable
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    private readonly IEjecutorServicios _ejecutor;

    /// <param name="nota">Aviso informativo, por ejemplo el resultado del corte que el Dueño acaba de hacer.</param>
    /// <param name="bloqueo">Por qué no se puede abrir caja ahora (D-33); solo queda cerrar sesión.</param>
    public AbrirCajaDialogViewModel(IEjecutorServicios ejecutor, string nombre, DateTime ahoraLocal, string? nota = null, string? bloqueo = null)
    {
        _ejecutor = ejecutor;
        Nota = nota;
        Bloqueada = bloqueo is not null;
        _mensaje = bloqueo;

        // D-24: sin nombre de turno; se muestra el día y la hora.
        var fecha = ahoraLocal.ToString("dddd d 'de' MMMM · HH:mm", Espanol);
        Saludo = $"Hola, {nombre}. {char.ToUpper(fecha[0], Espanol)}{fecha[1..]}";
    }

    public string Saludo { get; }

    public string? Nota { get; }

    public bool Bloqueada { get; }

    // Atajos del prototipo (pantalla 01b); los configura el Dueño (D-43). El monto se puede escribir a mano con "Otro monto".
    [ObservableProperty]
    private IReadOnlyList<decimal> _montosRapidos = [];

    public async Task CargarAsync()
    {
        try
        {
            var montos = await _ejecutor.EjecutarAsync<CajaService, IReadOnlyList<Dinero>>(c => c.MontosRapidosAsync());
            MontosRapidos = montos.Select(m => m.Valor).ToList();
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudieron leer los montos rápidos; escribe el monto a mano. ({error.Message})";
        }
    }

    [ObservableProperty]
    private string _montoTexto = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AbrirCommand))]
    private bool _ocupado;

    /// <summary>La vista enfoca el campo cuando esto cambia (botón "Otro monto").</summary>
    public event EventHandler? EnfocarMonto;

    [RelayCommand]
    private void ElegirMonto(decimal monto)
    {
        MontoTexto = monto.ToString("N2", CultureInfo.InvariantCulture);
        if (!Bloqueada)
        {
            Mensaje = null;
        }
    }

    [RelayCommand]
    private void OtroMonto()
    {
        MontoTexto = string.Empty;
        EnfocarMonto?.Invoke(this, EventArgs.Empty);
    }

    private bool PuedeAbrir() => !Ocupado && !Bloqueada;

    [RelayCommand(CanExecute = nameof(PuedeAbrir))]
    private async Task AbrirAsync()
    {
        if (!LectorDinero.Intentar(MontoTexto, out var fondo))
        {
            Mensaje = "Escribe el fondo en pesos, por ejemplo 500.";
            return;
        }

        Ocupado = true;
        try
        {
            var turno = await _ejecutor.EjecutarAsync<CajaService, Resultado<TurnoDto>>(c => c.AbrirCajaAsync(fondo));
            if (turno.EsFalla)
            {
                Mensaje = turno.MensajeError;
                return;
            }

            Cerrar(turno.Valor);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo abrir la caja. Inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void CerrarSesion() => Cerrar(null);
}

public enum EleccionTurnoAjeno
{
    CerrarSesion,
    HacerCorte,
    EntrarSinVender,
}

/// <summary>
/// D-38: el Dueño entra y otra persona dejó su turno abierto. Elige hacer ese corte, entrar sin
/// vender (Reportes, Catálogo, Ajustes) o cerrar sesión.
/// </summary>
public sealed partial class TurnoAjenoDialogViewModel(TurnoDto turno) : DialogoViewModel<EleccionTurnoAjeno>
{
    public string Titulo => $"{turno.NombreUsuario} tiene un turno abierto";

    public string Explicacion =>
        $"{turno.NombreUsuario} abrió la caja a las {turno.AperturaLocal:HH:mm} con {turno.FondoInicial} y no ha hecho su corte. " +
        "Mientras ese turno siga abierto, nadie más puede abrir caja.";

    public string TextoCorte => $"Hacer el corte de {turno.NombreUsuario}";

    [RelayCommand]
    private void HacerCorte() => Cerrar(EleccionTurnoAjeno.HacerCorte);

    [RelayCommand]
    private void EntrarSinVender() => Cerrar(EleccionTurnoAjeno.EntrarSinVender);

    [RelayCommand]
    private void CerrarSesion() => Cerrar(EleccionTurnoAjeno.CerrarSesion);
}

/// <summary>Primer ingreso del Dueño: ofrece la plantilla de catálogo de Colima (RF-08, D-21).</summary>
public sealed partial class PlantillaDialogViewModel(IEjecutorServicios ejecutor) : DialogoViewModel<bool>
{
    public IReadOnlyList<string> Categorias { get; } = ["Res", "Cerdo", "Pollo", "Salchichonería", "Empaquetados"];

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UsarPlantillaCommand))]
    private bool _ocupado;

    private bool PuedeUsar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeUsar))]
    private async Task UsarPlantillaAsync()
    {
        Ocupado = true;
        try
        {
            var resultado = await ejecutor.EjecutarAsync<CatalogoService, Resultado>(c => c.AplicarPlantillaAsync());
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Cerrar(true);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo cargar la plantilla. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void EmpezarVacio() => Cerrar(false);
}
