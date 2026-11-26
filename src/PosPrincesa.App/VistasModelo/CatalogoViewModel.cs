using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;

namespace PosPrincesa.App.VistasModelo;

public sealed record EncabezadoTipo(string Nombre, string Detalle);

public sealed partial class ProductoFilaViewModel(ProductoDto producto, IReadOnlyList<string> precios, bool alterna) : ObservableObject
{
    public ProductoDto Producto { get; } = producto;

    public string Nombre => Producto.Nombre;

    public string Unidad => Producto.Unidad == UnidadVenta.Kilo ? "kg" : "pieza";

    public string PrecioNormal => Producto.PrecioNormal.EsCero ? "Sin precio" : Producto.PrecioNormal.ToString();

    public IReadOnlyList<string> Precios { get; } = precios;

    public bool Favorito => Producto.Favorito;

    public bool Activo => Producto.Activo;

    public bool Alterna { get; } = alterna;

    [ObservableProperty]
    private bool _seleccionado;
}

public sealed record GrupoCategoria(string Titulo, IReadOnlyList<ProductoFilaViewModel> Filas);

public sealed record FilaHistorial(string Cambio, string Detalle);

/// <summary>Pantalla 11 Catálogo (RF-05 a RF-11). Todos consultan; solo el Dueño edita (sección 7).</summary>
public sealed partial class CatalogoViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos) : ObservableObject, ICargable, IRecibeEscaneo
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    private CatalogoDto? _catalogo;
    private int? _categoriaFiltro;

    public ObservableCollection<OpcionViewModel> Filtros { get; } = [];

    public ObservableCollection<EncabezadoTipo> Columnas { get; } = [];

    public ObservableCollection<GrupoCategoria> Grupos { get; } = [];

    public ObservableCollection<TipoClienteDto> Tipos { get; } = [];

    public ObservableCollection<FilaHistorial> Historial { get; } = [];

    [ObservableProperty]
    private bool _puedeEditar;

    [ObservableProperty]
    private ProductoFilaViewModel? _seleccionado;

    [ObservableProperty]
    private string _tituloHistorial = "Historial de precio";

    [ObservableProperty]
    private string? _mensaje;

    // D-45 (Q-14): el rótulo de la plantilla solo aparece si el catálogo empezó con ella.
    [ObservableProperty]
    private string _subtitulo = "Solo el dueño puede editar";

    public async Task CargarAsync()
    {
        try
        {
            _catalogo = await ejecutor.EjecutarAsync<CatalogoService, CatalogoDto>(c => c.ObtenerAsync());
            PuedeEditar = _catalogo.PuedeEditar;
            Subtitulo = _catalogo.PlantillaUsada
                ? "Plantilla inicial de Colima, editable · Solo el dueño puede editar"
                : "Solo el dueño puede editar";
            Mensaje = null;
            ConstruirFiltros();
            ConstruirTabla();

            Tipos.Clear();
            foreach (var tipo in _catalogo.TiposCliente)
            {
                Tipos.Add(tipo);
            }

            var primero = Grupos.SelectMany(g => g.Filas).FirstOrDefault(f => f.Producto.Id == Seleccionado?.Producto.Id)
                ?? Grupos.SelectMany(g => g.Filas).FirstOrDefault();
            await SeleccionarAsync(primero);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo leer el catálogo. ({error.Message})";
        }
    }

    private void ConstruirFiltros()
    {
        Filtros.Clear();
        var todas = new OpcionViewModel($"Todas {_catalogo!.Productos.Count}", null);
        Filtros.Add(todas);
        foreach (var categoria in _catalogo.Categorias)
        {
            Filtros.Add(new OpcionViewModel($"{categoria.Nombre} {categoria.CantidadProductos}", categoria.Id));
        }

        var actual = Filtros.FirstOrDefault(f => (int?)f.Valor == _categoriaFiltro) ?? todas;
        _categoriaFiltro = (int?)actual.Valor;
        actual.Seleccionado = true;
    }

    private void ConstruirTabla()
    {
        Columnas.Clear();
        foreach (var tipo in _catalogo!.TiposCliente)
        {
            Columnas.Add(new EncabezadoTipo(tipo.Nombre, tipo.Columna));
        }

        Grupos.Clear();
        foreach (var categoria in _catalogo.Categorias.Where(c => _categoriaFiltro is null || c.Id == _categoriaFiltro))
        {
            var productos = _catalogo.Productos.Where(p => p.CategoriaId == categoria.Id).ToList();
            var filas = productos
                .Select((p, i) => new ProductoFilaViewModel(
                    p,
                    _catalogo.TiposCliente.Select(t => p.PrecioNormal.EsCero ? "—" : p.PrecioPorTipo[t.Id].ToString()).ToList(),
                    alterna: i % 2 == 1))
                .ToList();
            var texto = productos.Count == 1 ? "1 producto" : $"{productos.Count} productos";
            Grupos.Add(new GrupoCategoria($"{categoria.Nombre.ToUpper(Espanol)}  ·  {texto}", filas));
        }
    }

    [RelayCommand]
    private void Filtrar(OpcionViewModel filtro)
    {
        OpcionViewModel.Elegir(Filtros, filtro);
        _categoriaFiltro = (int?)filtro.Valor;
        ConstruirTabla();
    }

    [RelayCommand]
    private Task SeleccionarAsync(ProductoFilaViewModel? fila) => SeleccionarFilaAsync(fila);

    private async Task SeleccionarFilaAsync(ProductoFilaViewModel? fila)
    {
        foreach (var f in Grupos.SelectMany(g => g.Filas))
        {
            f.Seleccionado = f == fila;
        }

        Seleccionado = fila;
        Historial.Clear();
        if (fila is null)
        {
            TituloHistorial = "Historial de precio";
            return;
        }

        TituloHistorial = $"Historial de precio: {fila.Nombre}";
        var id = fila.Producto.Id;
        var registros = await ejecutor.EjecutarAsync<CatalogoService, IReadOnlyList<HistorialPrecioDto>>(c => c.HistorialAsync(id));
        foreach (var r in registros)
        {
            var cambio = r.EsAlta ? $"Alta del producto: {r.Nuevo}" : $"{r.Anterior} → {r.Nuevo}";
            Historial.Add(new FilaHistorial(cambio, $"{r.FechaLocal.ToString("d MMM yyyy", Espanol).Replace(".", string.Empty, StringComparison.Ordinal)} · {r.Usuario}"));
        }
    }

    [RelayCommand]
    private async Task NuevoProductoAsync()
    {
        if (_catalogo is null || !PuedeEditar)
        {
            return;
        }

        if (_catalogo.Categorias.Count == 0)
        {
            Mensaje = "Primero crea una categoría con \"Editar categorías\".";
            return;
        }

        if (await dialogos.MostrarAsync(new ProductoEditorDialogViewModel(ejecutor, _catalogo, null)))
        {
            await CargarAsync();
        }
    }

    /// <summary>"Editar" de la lista: el Dueño edita todo; el Cajero solo el código de barras (D-100).</summary>
    [RelayCommand]
    private async Task EditarProductoAsync(ProductoFilaViewModel fila)
    {
        if (_catalogo is null)
        {
            return;
        }

        await SeleccionarFilaAsync(fila);
        await AbrirEditorAsync(fila.Producto, null);
    }

    /// <summary>
    /// D-100: lo que manda el escáner en Catálogo. Si un producto tiene el código se abre su ventana de editar;
    /// si nadie lo tiene, el Dueño da de alta un producto nuevo con ese código.
    /// </summary>
    public async Task EscanearAsync(string codigo)
    {
        if (_catalogo is null)
        {
            return;
        }

        try
        {
            var id = await ejecutor.EjecutarAsync<CatalogoService, int?>(c => c.BuscarPorCodigoAsync(codigo));
            if (id is { } productoId && _catalogo.Productos.FirstOrDefault(p => p.Id == productoId) is { } producto)
            {
                var fila = Grupos.SelectMany(g => g.Filas).FirstOrDefault(f => f.Producto.Id == productoId);
                await SeleccionarFilaAsync(fila);
                await AbrirEditorAsync(producto, null);
                return;
            }

            if (!PuedeEditar)
            {
                Mensaje = $"Ningún producto tiene el código {codigo.Trim()}. Pide al dueño que dé de alta el producto, o abre \"Editar\" en el producto y escanéalo ahí.";
                return;
            }

            if (_catalogo.Categorias.Count == 0)
            {
                Mensaje = "Primero crea una categoría con \"Editar categorías\".";
                return;
            }

            Mensaje = null;
            if (await dialogos.MostrarAsync(new ProductoEditorDialogViewModel(ejecutor, _catalogo, null, codigo.Trim())))
            {
                await CargarAsync();
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo buscar el código. ({error.Message})";
        }
    }

    private async Task AbrirEditorAsync(ProductoDto producto, string? codigoEscaneado)
    {
        if (_catalogo is null)
        {
            return;
        }

        bool guardado;
        if (PuedeEditar)
        {
            guardado = await dialogos.MostrarAsync(new ProductoEditorDialogViewModel(ejecutor, _catalogo, producto));
        }
        else if (producto.Unidad != UnidadVenta.Pieza)
        {
            Mensaje = $"{producto.Nombre} se vende por kilo: no lleva código de barras. Solo el dueño cambia los demás datos.";
            return;
        }
        else
        {
            Mensaje = null;
            guardado = await dialogos.MostrarAsync(new CodigoBarrasDialogViewModel(ejecutor, producto, codigoEscaneado));
        }

        if (guardado)
        {
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task EditarCategoriasAsync()
    {
        if (PuedeEditar)
        {
            await dialogos.MostrarAsync(new CategoriasDialogViewModel(ejecutor));
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task EditarTipoAsync(TipoClienteDto? tipo)
    {
        if (PuedeEditar && await dialogos.MostrarAsync(new TipoClienteDialogViewModel(ejecutor, tipo)))
        {
            await CargarAsync();
        }
    }

    [RelayCommand]
    private async Task AjustarPreciosAsync()
    {
        if (_catalogo is not null && PuedeEditar && await dialogos.MostrarAsync(new AjustePreciosDialogViewModel(ejecutor, _catalogo)))
        {
            await CargarAsync();
        }
    }
}
