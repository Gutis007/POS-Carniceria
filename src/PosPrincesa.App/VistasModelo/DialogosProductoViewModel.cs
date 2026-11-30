using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.App.VistasModelo;

/// <summary>Renglón de la búsqueda de productos: nombre, categoría y precio del cliente (D-110).</summary>
public sealed class FilaBusquedaViewModel(ProductoVentaDto producto)
{
    public ProductoVentaDto Producto { get; } = producto;

    public string Nombre => Producto.Nombre;

    public string Categoria => Producto.Categoria;

    public string Precio => $"{Producto.Precio} / {(Producto.Unidad == UnidadVenta.Kilo ? "kg" : "pza")}";
}

/// <summary>Pestaña de la búsqueda: ★ Favoritos, Todos o una categoría.</summary>
public sealed partial class PestanaBusquedaViewModel(string nombre, int? cuenta, Func<ProductoVentaDto, bool> incluye) : ObservableObject
{
    public string Nombre { get; } = nombre;

    public string Cuenta { get; } = cuenta?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    public Func<ProductoVentaDto, bool> Incluye { get; } = incluye;

    [ObservableProperty]
    private bool _seleccionado;
}

/// <summary>
/// D-110: ventana "Buscar producto" (F3) de Ventas y Pedidos. Las pestañas de categoría viven aquí (★ Favoritos va
/// primero, CLAUDE.md sección 9). Escribir busca en todo el catálogo sin importar mayúsculas ni acentos (RN-16);
/// flechas para moverse, Enter para elegir y Esc para volver.
/// </summary>
public sealed partial class BuscarProductoDialogViewModel : DialogoViewModel<ProductoVentaDto>
{
    private readonly CatalogoVentaDto _catalogo;
    private readonly PestanaBusquedaViewModel _todos;

    public BuscarProductoDialogViewModel(CatalogoVentaDto catalogo, string precioDe)
    {
        _catalogo = catalogo;
        TituloPrecio = precioDe;
        var favoritos = new PestanaBusquedaViewModel("★ Favoritos", catalogo.Productos.Count(p => p.Favorito), p => p.Favorito);
        _todos = new PestanaBusquedaViewModel("Todos", catalogo.Productos.Count, _ => true);
        Pestanas.Add(favoritos);
        Pestanas.Add(_todos);
        foreach (var categoria in catalogo.Categorias)
        {
            var id = categoria.Id;
            Pestanas.Add(new PestanaBusquedaViewModel(categoria.Nombre, categoria.Productos, p => p.CategoriaId == id));
        }

        ElegirPestana(favoritos.Cuenta == "0" ? _todos : favoritos);
    }

    /// <summary>Encabezado de la columna de precio, por ejemplo "Precio (Taquería)".</summary>
    public string TituloPrecio { get; }

    public ObservableCollection<PestanaBusquedaViewModel> Pestanas { get; } = [];

    public ObservableCollection<FilaBusquedaViewModel> Filas { get; } = [];

    [ObservableProperty]
    private string _texto = string.Empty;

    [ObservableProperty]
    private FilaBusquedaViewModel? _seleccionada;

    [ObservableProperty]
    private string? _mensaje;

    partial void OnTextoChanged(string value)
    {
        // Al escribir se busca en todo el catálogo, sin importar la pestaña.
        if (!string.IsNullOrWhiteSpace(value))
        {
            Marcar(_todos);
        }

        Filtrar();
    }

    [RelayCommand]
    private void ElegirPestana(PestanaBusquedaViewModel pestana)
    {
        Marcar(pestana);
        if (Texto.Length > 0)
        {
            Texto = string.Empty;
            return;
        }

        Filtrar();
    }

    private void Marcar(PestanaBusquedaViewModel pestana)
    {
        foreach (var p in Pestanas)
        {
            p.Seleccionado = p == pestana;
        }
    }

    private void Filtrar()
    {
        var pestana = Pestanas.FirstOrDefault(p => p.Seleccionado) ?? _todos;
        var texto = Texto.Trim();
        var productos = texto.Length > 0
            ? _catalogo.Productos.Where(p => BuscadorTexto.Coincide(texto, p.Nombre) || BuscadorTexto.Coincide(texto, p.Categoria))
            : _catalogo.Productos.Where(pestana.Incluye);
        Filas.Clear();
        foreach (var producto in productos)
        {
            Filas.Add(new FilaBusquedaViewModel(producto));
        }

        Seleccionada = Filas.FirstOrDefault();
        Mensaje = Filas.Count == 0 ? (texto.Length > 0 ? $"No hay productos que se llamen \"{texto}\"." : "Esta pestaña no tiene productos activos.") : null;
    }

    public void Mover(int paso)
    {
        if (Filas.Count == 0)
        {
            return;
        }

        var actual = Seleccionada is null ? -1 : Filas.IndexOf(Seleccionada);
        Seleccionada = Filas[Math.Clamp(actual + paso, 0, Filas.Count - 1)];
    }

    [RelayCommand]
    private void Aceptar()
    {
        if (Seleccionada is not { } fila)
        {
            Mensaje = "Elige un producto de la lista.";
            return;
        }

        Cerrar(fila.Producto);
    }

    [RelayCommand]
    private void ElegirFila(FilaBusquedaViewModel fila) => Cerrar(fila.Producto);

    [RelayCommand]
    private void Cancelar() => Cerrar(null);
}

/// <summary>Cantidad elegida en la ventana de cantidad.</summary>
public sealed record CantidadElegida(decimal Cantidad);

/// <summary>
/// D-110 y D-111: ventana de cantidad. Por kilo pesa con la báscula (si hay una configurada en Ajustes) y la vuelve
/// a leer cada momento hasta que el cajero escribe a mano; por pieza empieza en 1. El precio y el importe estimado
/// los calcula el servicio (RN-01, RN-02); la pantalla solo los muestra.
/// </summary>
public sealed partial class CantidadDialogViewModel : DialogoViewModel<CantidadElegida>, ICargable
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    private readonly IEjecutorServicios _ejecutor;
    private readonly Func<decimal, Task<Resultado<EstimacionRenglonDto>>> _estimar;
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool _poniendoPeso;
    private bool _editadoAMano;
    private bool _leyendo;
    private int _turnoEstimacion;

    public CantidadDialogViewModel(
        IEjecutorServicios ejecutor,
        ProductoVentaDto producto,
        Func<decimal, Task<Resultado<EstimacionRenglonDto>>> estimar,
        decimal? cantidadInicial = null,
        string textoAccion = "Agregar")
    {
        _ejecutor = ejecutor;
        _estimar = estimar;
        Producto = producto;
        TextoAccion = textoAccion;
        _cantidadTexto = cantidadInicial is { } c
            ? c.ToString(EsKilo ? "0.000" : "0", Invariante)
            : EsKilo ? string.Empty : "1";
        _reloj.Tick += async (_, _) => await AlLatirAsync();
    }

    public ProductoVentaDto Producto { get; }

    public bool EsKilo => Producto.Unidad == UnidadVenta.Kilo;

    public string Titulo => Producto.Nombre;

    public string Detalle => $"{(Producto.Categoria.Length > 0 ? Producto.Categoria + " · " : string.Empty)}{Producto.Precio} / {(EsKilo ? "kg" : "pza")}";

    public string Etiqueta => EsKilo ? "Kilos" : "Piezas";

    public string TextoAccion { get; }

    [ObservableProperty]
    private string _cantidadTexto;

    [ObservableProperty]
    private string _importeTexto = "—";

    [ObservableProperty]
    private string? _estadoBascula;

    [ObservableProperty]
    private bool _hayBascula;

    [ObservableProperty]
    private string? _mensaje;

    public async Task CargarAsync()
    {
        if (EsKilo)
        {
            await PesarAsync(mostrarProblemas: true);
            if (HayBascula)
            {
                _reloj.Start();
            }
        }

        await EstimarAsync();
    }

    partial void OnCantidadTextoChanged(string value)
    {
        if (!_poniendoPeso)
        {
            // Si el cajero escribe, la báscula deja de cambiarle el número.
            _editadoAMano = true;
        }

        _ = EstimarAsync();
    }

    /// <summary>"Pesar otra vez": vuelve a tomar el peso de la báscula aunque se haya escrito a mano.</summary>
    [RelayCommand]
    private async Task PesarDeNuevoAsync()
    {
        _editadoAMano = false;
        await PesarAsync(mostrarProblemas: true);
        if (HayBascula && !_reloj.IsEnabled)
        {
            _reloj.Start();
        }
    }

    private async Task AlLatirAsync()
    {
        if (!_editadoAMano && !_leyendo)
        {
            await PesarAsync(mostrarProblemas: false);
        }
    }

    private async Task PesarAsync(bool mostrarProblemas)
    {
        _leyendo = true;
        try
        {
            var lectura = await _ejecutor.EjecutarAsync<BasculaService, LecturaPeso>(b => b.LeerAsync());
            HayBascula = lectura.HayBascula;
            if (!lectura.HayBascula)
            {
                EstadoBascula = "Sin báscula: escribe los kilos. La báscula se configura en Ajustes.";
                return;
            }

            if (lectura.Kilos is not { } kilos)
            {
                if (mostrarProblemas || EstadoBascula is null)
                {
                    EstadoBascula = lectura.Problema ?? "La báscula no mandó el peso.";
                }

                return;
            }

            if (_editadoAMano)
            {
                return;
            }

            _poniendoPeso = true;
            CantidadTexto = kilos.ToString("0.000", Invariante);
            _poniendoPeso = false;
            EstadoBascula = lectura.Estable ? "Peso de la báscula ✓" : "El peso todavía se mueve…";
        }
        catch (Exception error)
        {
            EstadoBascula = $"No se pudo leer la báscula. Escribe los kilos. ({error.Message})";
        }
        finally
        {
            _leyendo = false;
        }
    }

    private bool LeerCantidad(out decimal cantidad) =>
        decimal.TryParse(CantidadTexto.Trim().Replace(',', '.'), NumberStyles.Number, Invariante, out cantidad);

    private async Task EstimarAsync()
    {
        var turno = ++_turnoEstimacion;
        if (!LeerCantidad(out var cantidad))
        {
            ImporteTexto = "—";
            return;
        }

        var estimacion = await _estimar(cantidad);
        if (turno != _turnoEstimacion)
        {
            return;
        }

        ImporteTexto = estimacion.EsExito ? estimacion.Valor.Importe.ToString() : "—";
    }

    [RelayCommand]
    private async Task AceptarAsync()
    {
        if (!LeerCantidad(out var cantidad))
        {
            Mensaje = EsKilo ? "Escribe los kilos con punto decimal, por ejemplo 1.250." : "Escribe cuántas piezas, por ejemplo 2.";
            return;
        }

        // RN-12: el servicio revisa la cantidad antes de cerrar la ventana.
        var revisada = await _estimar(cantidad);
        if (revisada.EsFalla)
        {
            Mensaje = revisada.MensajeError;
            return;
        }

        _reloj.Stop();
        Cerrar(new CantidadElegida(revisada.Valor.Cantidad.Valor));
    }

    [RelayCommand]
    private void Cancelar()
    {
        _reloj.Stop();
        Cerrar(null);
    }
}
