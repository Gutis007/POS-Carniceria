using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Valores;

namespace PosPrincesa.App.VistasModelo;

public sealed partial class PrecioListaCampo(int tipoId, string nombre, string texto) : ObservableObject
{
    public int TipoId { get; } = tipoId;

    public string Etiqueta { get; } = $"Precio {nombre} (lista propia)";

    [ObservableProperty]
    private string _texto = texto;
}

/// <summary>Ventanas 11c Nuevo producto y 11f Editar producto. Devuelve true si guardó.</summary>
public sealed partial class ProductoEditorDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;
    private readonly int? _id;

    /// <param name="codigoEscaneado">D-100: producto nuevo desde un código que nadie tiene; empieza por pieza.</param>
    public ProductoEditorDialogViewModel(IEjecutorServicios ejecutor, CatalogoDto catalogo, ProductoDto? producto, string? codigoEscaneado = null)
    {
        _ejecutor = ejecutor;
        _id = producto?.Id;
        EsNuevo = producto is null;
        Titulo = EsNuevo ? "Nuevo producto" : "Editar producto";
        _nombre = producto?.Nombre ?? string.Empty;
        _favorito = producto?.Favorito ?? false;
        _activo = producto?.Activo ?? true;
        _codigoBarras = producto?.CodigoBarras ?? codigoEscaneado ?? string.Empty;
        _precioNormalTexto = producto is { PrecioNormal.EsPositivo: true } ? producto.PrecioNormal.Valor.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;

        foreach (var categoria in catalogo.Categorias)
        {
            Categorias.Add(new OpcionViewModel(categoria.Nombre, categoria.Id) { Seleccionado = categoria.Id == producto?.CategoriaId });
        }

        var porPieza = producto?.Unidad == UnidadVenta.Pieza || (producto is null && codigoEscaneado is not null);
        Unidades.Add(new OpcionViewModel("Kilo", UnidadVenta.Kilo) { Seleccionado = !porPieza });
        Unidades.Add(new OpcionViewModel("Pieza", UnidadVenta.Pieza) { Seleccionado = porPieza });

        foreach (var tipo in catalogo.TiposCliente.Where(t => t.Modo == ModoPrecio.ListaPropia))
        {
            var actual = producto is not null && producto.PrecioLista.TryGetValue(tipo.Id, out var p)
                ? p.Valor.ToString("0.00", CultureInfo.InvariantCulture)
                : string.Empty;
            PreciosLista.Add(new PrecioListaCampo(tipo.Id, tipo.Nombre, actual));
        }

        var porcentaje = catalogo.TiposCliente.Where(t => t.Modo == ModoPrecio.Porcentaje).Select(t => t.Nombre).ToList();
        Aviso = (porcentaje.Count > 0 ? $"{Texto.Unir(porcentaje)} se {(porcentaje.Count == 1 ? "calcula" : "calculan")} con su porcentaje sobre el precio normal. " : string.Empty)
            + "Deja vacío un precio de lista para cobrar el precio normal. "
            + (EsNuevo ? "El alta queda en el historial de precios." : "Cada cambio de precio queda en el historial.");
    }

    public string Titulo { get; }

    public bool EsNuevo { get; }

    public string Aviso { get; }

    public ObservableCollection<OpcionViewModel> Categorias { get; } = [];

    public ObservableCollection<OpcionViewModel> Unidades { get; } = [];

    public ObservableCollection<PrecioListaCampo> PreciosLista { get; } = [];

    [ObservableProperty]
    private string _nombre;

    [ObservableProperty]
    private string _precioNormalTexto;

    [ObservableProperty]
    private bool _favorito;

    [ObservableProperty]
    private bool _activo;

    /// <summary>D-100: solo para productos por pieza; se escanea o se escribe.</summary>
    [ObservableProperty]
    private string _codigoBarras;

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    private bool _ocupado;

    [RelayCommand]
    private void ElegirCategoria(OpcionViewModel opcion) => OpcionViewModel.Elegir(Categorias, opcion);

    [RelayCommand]
    private void ElegirUnidad(OpcionViewModel opcion) => OpcionViewModel.Elegir(Unidades, opcion);

    private bool PuedeGuardar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        if (Categorias.FirstOrDefault(c => c.Seleccionado)?.Valor is not int categoriaId)
        {
            Mensaje = "Elige la categoría del producto.";
            return;
        }

        if (!LectorDinero.Intentar(PrecioNormalTexto, out var precio))
        {
            Mensaje = "Escribe el precio normal en pesos, por ejemplo 185.";
            return;
        }

        var listas = new Dictionary<int, Dinero?>();
        foreach (var campo in PreciosLista)
        {
            if (string.IsNullOrWhiteSpace(campo.Texto))
            {
                listas[campo.TipoId] = null;
            }
            else if (LectorDinero.Intentar(campo.Texto, out var deLista))
            {
                listas[campo.TipoId] = deLista;
            }
            else
            {
                Mensaje = $"Revisa el {campo.Etiqueta.ToLowerInvariant()}: escribe pesos, por ejemplo 175, o déjalo vacío.";
                return;
            }
        }

        var unidad = (UnidadVenta)Unidades.Single(u => u.Seleccionado).Valor!;
        var datos = new ProductoEdicion(_id, Nombre, categoriaId, unidad, precio, Favorito, Activo, listas, CodigoBarras);

        Ocupado = true;
        try
        {
            var resultado = await _ejecutor.EjecutarAsync<CatalogoService, Resultado<int>>(c => c.GuardarProductoAsync(datos));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Cerrar(true);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo guardar. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

/// <summary>
/// D-100: ventana "Código de barras" de un producto por pieza. Cualquiera la usa (también el Cajero); lo demás
/// del producto sigue siendo solo del Dueño (sección 7). Devuelve true si guardó.
/// </summary>
public sealed partial class CodigoBarrasDialogViewModel(IEjecutorServicios ejecutor, ProductoDto producto, string? codigoEscaneado)
    : DialogoViewModel<bool>
{
    public string Titulo => $"Código de barras · {producto.Nombre}";

    public string Actual => producto.CodigoBarras is { } c ? $"Código actual: {c}" : "Este producto todavía no tiene código.";

    public bool TieneCodigo => producto.CodigoBarras is not null;

    [ObservableProperty]
    private string _codigo = codigoEscaneado ?? producto.CodigoBarras ?? string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private Task GuardarAsync() => GuardarCodigoAsync(Codigo);

    [RelayCommand]
    private Task QuitarAsync() => GuardarCodigoAsync(null);

    private async Task GuardarCodigoAsync(string? codigo)
    {
        var id = producto.Id;
        var hecho = await ejecutor.EjecutarAsync<CatalogoService, Resultado>(c => c.AsignarCodigoBarrasAsync(id, codigo));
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

public sealed partial class CategoriaFila(CategoriaDto categoria) : ObservableObject
{
    public CategoriaDto Categoria { get; } = categoria;

    public string Productos => Categoria.CantidadProductos == 1 ? "1 producto" : $"{Categoria.CantidadProductos} productos";

    // RN-21: solo se borra si no tiene productos.
    public bool SePuedeBorrar => Categoria.CantidadProductos == 0;

    [ObservableProperty]
    private string _nombre = categoria.Nombre;
}

/// <summary>Ventana 11b Categorías del catálogo (RF-06, RN-21).</summary>
public sealed partial class CategoriasDialogViewModel(IEjecutorServicios ejecutor) : DialogoViewModel<bool>, ICargable
{
    public ObservableCollection<CategoriaFila> Categorias { get; } = [];

    [ObservableProperty]
    private string _nueva = string.Empty;

    [ObservableProperty]
    private string? _mensaje;

    public async Task CargarAsync()
    {
        var catalogo = await ejecutor.EjecutarAsync<CatalogoService, CatalogoDto>(c => c.ObtenerAsync());
        Categorias.Clear();
        foreach (var categoria in catalogo.Categorias)
        {
            Categorias.Add(new CategoriaFila(categoria));
        }
    }

    private async Task EjecutarAsync(Func<CatalogoService, Task<Resultado>> accion)
    {
        try
        {
            var resultado = await ejecutor.EjecutarAsync(accion);
            Mensaje = resultado.EsFalla ? resultado.MensajeError : null;
            await CargarAsync();
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo guardar. ({error.Message})";
        }
    }

    [RelayCommand]
    private async Task AgregarAsync()
    {
        var nombre = Nueva;
        await EjecutarAsync(c => c.CrearCategoriaAsync(nombre));
        if (Mensaje is null)
        {
            Nueva = string.Empty;
        }
    }

    [RelayCommand]
    private Task RenombrarAsync(CategoriaFila fila) =>
        fila.Nombre == fila.Categoria.Nombre ? Task.CompletedTask : EjecutarAsync(c => c.RenombrarCategoriaAsync(fila.Categoria.Id, fila.Nombre));

    [RelayCommand]
    private Task SubirAsync(CategoriaFila fila) => EjecutarAsync(c => c.MoverCategoriaAsync(fila.Categoria.Id, -1));

    [RelayCommand]
    private Task BajarAsync(CategoriaFila fila) => EjecutarAsync(c => c.MoverCategoriaAsync(fila.Categoria.Id, 1));

    [RelayCommand]
    private Task BorrarAsync(CategoriaFila fila) => EjecutarAsync(c => c.EliminarCategoriaAsync(fila.Categoria.Id));

    [RelayCommand]
    private void Listo() => Cerrar(true);
}

/// <summary>Ventana 11d Editar tipo de cliente (RF-11, P-04). Devuelve true si guardó.</summary>
public sealed partial class TipoClienteDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;
    private readonly int? _id;

    public TipoClienteDialogViewModel(IEjecutorServicios ejecutor, TipoClienteDto? tipo)
    {
        _ejecutor = ejecutor;
        _id = tipo?.Id;
        Titulo = tipo is null ? "Nuevo tipo de cliente" : "Editar tipo de cliente";
        _nombre = tipo?.Nombre ?? string.Empty;
        _porcentajeTexto = tipo?.Porcentaje?.Valor.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
        Modos.Add(new OpcionViewModel("Lista de precios propia", ModoPrecio.ListaPropia) { Seleccionado = tipo is null || tipo.Modo == ModoPrecio.ListaPropia });
        Modos.Add(new OpcionViewModel("Porcentaje menos que el precio normal", ModoPrecio.Porcentaje) { Seleccionado = tipo?.Modo == ModoPrecio.Porcentaje });
    }

    public string Titulo { get; }

    public ObservableCollection<OpcionViewModel> Modos { get; } = [];

    public bool EsPorcentaje => Modos.FirstOrDefault(m => m.Seleccionado)?.Valor is ModoPrecio.Porcentaje;

    [ObservableProperty]
    private string _nombre;

    [ObservableProperty]
    private string _porcentajeTexto;

    [ObservableProperty]
    private string? _mensaje;

    [RelayCommand]
    private void ElegirModo(OpcionViewModel opcion)
    {
        OpcionViewModel.Elegir(Modos, opcion);
        OnPropertyChanged(nameof(EsPorcentaje));
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var modo = EsPorcentaje ? ModoPrecio.Porcentaje : ModoPrecio.ListaPropia;
        Porcentaje? porcentaje = null;
        if (modo == ModoPrecio.Porcentaje)
        {
            if (!decimal.TryParse(PorcentajeTexto.Replace("%", string.Empty, StringComparison.Ordinal).Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor))
            {
                Mensaje = "Escribe el porcentaje, por ejemplo 5.";
                return;
            }

            var creado = Porcentaje.Crear(valor);
            if (creado.EsFalla)
            {
                Mensaje = creado.MensajeError;
                return;
            }

            porcentaje = creado.Valor;
        }

        var (id, nombre) = (_id, Nombre);
        try
        {
            var resultado = await _ejecutor.EjecutarAsync<CatalogoService, Resultado>(c => c.GuardarTipoClienteAsync(id, nombre, modo, porcentaje));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Cerrar(true);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo guardar. ({error.Message})";
        }
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

public sealed record FilaVistaPrevia(string Producto, string Antes, string Despues);

/// <summary>Ventana 11e Ajustar precios por porcentaje (RF-10, P-03). Devuelve true si aplicó.</summary>
public sealed partial class AjustePreciosDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;

    public AjustePreciosDialogViewModel(IEjecutorServicios ejecutor, CatalogoDto catalogo)
    {
        _ejecutor = ejecutor;
        var conPrecio = catalogo.Productos.Where(p => p.PrecioNormal.EsPositivo).ToList();
        Alcances.Add(new OpcionViewModel($"Todas ({conPrecio.Count})", null) { Seleccionado = true });
        foreach (var categoria in catalogo.Categorias)
        {
            Alcances.Add(new OpcionViewModel($"{categoria.Nombre} ({conPrecio.Count(p => p.CategoriaId == categoria.Id)})", categoria.Id));
        }

        Sentidos.Add(new OpcionViewModel("Subir", 1m) { Seleccionado = true });
        Sentidos.Add(new OpcionViewModel("Bajar", -1m));

        var porcentaje = catalogo.TiposCliente.Where(t => t.Modo == ModoPrecio.Porcentaje).Select(t => t.Nombre).ToList();
        var lista = catalogo.TiposCliente.Where(t => t.Modo == ModoPrecio.ListaPropia).Select(t => t.Nombre).ToList();
        Aviso = "Cambia el precio normal. "
            + (porcentaje.Count > 0 ? $"{Texto.Unir(porcentaje)} se {(porcentaje.Count == 1 ? "recalcula sola porque usa" : "recalculan solas porque usan")} porcentaje. " : string.Empty)
            + (lista.Count > 0 ? $"La lista propia de {Texto.Unir(lista)} y los precios especiales no cambian. " : "Los precios especiales no cambian. ")
            + "Cada cambio queda en el historial de precios.";
    }

    public ObservableCollection<OpcionViewModel> Alcances { get; } = [];

    public ObservableCollection<OpcionViewModel> Sentidos { get; } = [];

    public ObservableCollection<FilaVistaPrevia> VistaPrevia { get; } = [];

    public string Aviso { get; }

    [ObservableProperty]
    private string _porcentajeTexto = string.Empty;

    [ObservableProperty]
    private string _textoAplicar = "Aplicar";

    [ObservableProperty]
    private string? _mensaje;

    partial void OnPorcentajeTextoChanged(string value) => _ = ActualizarAsync();

    [RelayCommand]
    private Task ElegirAlcanceAsync(OpcionViewModel opcion)
    {
        OpcionViewModel.Elegir(Alcances, opcion);
        return ActualizarAsync();
    }

    [RelayCommand]
    private Task ElegirSentidoAsync(OpcionViewModel opcion)
    {
        OpcionViewModel.Elegir(Sentidos, opcion);
        return ActualizarAsync();
    }

    private bool LeerAjuste(out decimal porcentajeConSigno, out int? categoriaId)
    {
        categoriaId = (int?)Alcances.Single(a => a.Seleccionado).Valor;
        var signo = (decimal)Sentidos.Single(s => s.Seleccionado).Valor!;
        var leido = decimal.TryParse(PorcentajeTexto.Replace("%", string.Empty, StringComparison.Ordinal).Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor);
        porcentajeConSigno = signo * valor;
        return leido && valor > 0m;
    }

    private async Task ActualizarAsync()
    {
        VistaPrevia.Clear();
        TextoAplicar = "Aplicar";
        if (!LeerAjuste(out var porcentaje, out var categoriaId))
        {
            return;
        }

        var previa = await _ejecutor.EjecutarAsync<CatalogoService, Resultado<IReadOnlyList<VistaPreviaAjusteDto>>>(c => c.PrevisualizarAjusteAsync(porcentaje, categoriaId));
        if (previa.EsFalla)
        {
            Mensaje = previa.MensajeError;
            return;
        }

        Mensaje = null;
        foreach (var fila in previa.Valor)
        {
            var unidad = fila.Unidad == UnidadVenta.Kilo ? "kg" : "pieza";
            VistaPrevia.Add(new FilaVistaPrevia(fila.Producto, $"{fila.Antes} / {unidad}", $"{fila.Despues} / {unidad}"));
        }

        TextoAplicar = previa.Valor.Count == 1 ? "Aplicar a 1 producto" : $"Aplicar a {previa.Valor.Count} productos";
    }

    [RelayCommand]
    private async Task AplicarAsync()
    {
        if (!LeerAjuste(out var porcentaje, out var categoriaId))
        {
            Mensaje = "Escribe el porcentaje, por ejemplo 5.";
            return;
        }

        try
        {
            var resultado = await _ejecutor.EjecutarAsync<CatalogoService, Resultado<int>>(c => c.AjustarPreciosAsync(porcentaje, categoriaId));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Cerrar(true);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo aplicar el ajuste. ({error.Message})";
        }
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}
