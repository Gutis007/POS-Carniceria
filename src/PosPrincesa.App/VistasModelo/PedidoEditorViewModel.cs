using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PosPrincesa.App.Navegacion;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Servicios;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using PosPrincesa.Dominio.Reglas;

namespace PosPrincesa.App.VistasModelo;

public sealed class RenglonPedidoViewModel(RenglonPedidoDto renglon, int numero)
{
    public RenglonPedidoDto Renglon { get; } = renglon;

    public int Numero { get; } = numero;

    public string Producto => Renglon.Producto;

    public string Cantidad => Renglon.Cantidad.ToString();

    public string Precio => Renglon.Precio.ToString();

    public string Importe => Renglon.Importe.ToString();
}

/// <summary>
/// Pantallas 07 Nuevo pedido y 07b Editar pedido (RF-30, RF-31). Los precios los pone el servicio:
/// al capturar el renglón (RN-19) y, al editar, los renglones nuevos con el precio de hoy (P-01).
/// </summary>
public sealed partial class PedidoEditorViewModel : ObservableObject, ICargable
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    private readonly IEjecutorServicios _ejecutor;
    private readonly IDialogoService _dialogos;
    private readonly Action<string?> _alTerminar;
    private readonly int? _pedidoId;
    private readonly int? _clienteInicial;
    private readonly List<RenglonPedidoDto> _renglones = [];
    private CatalogoVentaDto _catalogo = new([], []);
    private bool _actualizandoTexto;

    private PedidoEditorViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos, int? pedidoId, int? clienteId, Action<string?> alTerminar)
    {
        _ejecutor = ejecutor;
        _dialogos = dialogos;
        _pedidoId = pedidoId;
        _clienteInicial = clienteId;
        _alTerminar = alTerminar;
    }

    public static PedidoEditorViewModel Nuevo(IEjecutorServicios ejecutor, IDialogoService dialogos, int? clienteId, Action<string?> alTerminar) =>
        new(ejecutor, dialogos, null, clienteId, alTerminar);

    public static PedidoEditorViewModel Editar(IEjecutorServicios ejecutor, IDialogoService dialogos, int pedidoId, Action<string?> alTerminar) =>
        new(ejecutor, dialogos, pedidoId, null, alTerminar);

    public bool EsNuevo => _pedidoId is null;

    public string Titulo => EsNuevo ? "Nuevo pedido" : "Editar pedido";

    public string TextoGuardar => EsNuevo ? "Guardar pedido" : "Guardar cambios";

    public string TextoSalir => EsNuevo ? "Cancelar" : "Volver sin guardar";

    public string NotaPrecios => EsNuevo
        ? "Los precios quedan fijos al guardar el pedido: al surtirlo se cobra este total, aunque cambie el catálogo."
        : "Cada renglón conserva el precio con que se capturó. Un renglón nuevo usa el precio de hoy.";

    public ObservableCollection<RenglonPedidoViewModel> Renglones { get; } = [];

    public ObservableCollection<ProductoVentaViewModel> Sugerencias { get; } = [];

    [ObservableProperty]
    private string _chipFolio = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayCliente))]
    private int? _clienteId;

    [ObservableProperty]
    private string _cliente = "Elige al cliente (F2)";

    [ObservableProperty]
    private string? _lista;

    [ObservableProperty]
    private DateTime? _fechaEntrega;

    [ObservableProperty]
    private string _horaEntrega = "08:00";

    [ObservableProperty]
    private string _nota = string.Empty;

    [ObservableProperty]
    private string _productoTexto = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaCantidad))]
    private ProductoVentaViewModel? _productoElegido;

    [ObservableProperty]
    private ProductoVentaViewModel? _sugerenciaSeleccionada;

    [ObservableProperty]
    private string _cantidadTexto = string.Empty;

    [ObservableProperty]
    private ResumenPedidoDto _resumen = new(0, 0m, 0, Dominio.Valores.Dinero.Cero);

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    private bool _ocupado;

    public bool HayCliente => ClienteId is not null;

    public string EtiquetaCantidad => ProductoElegido?.Producto.Unidad == UnidadVenta.Pieza ? "Cantidad (pza)" : "Cantidad (kg)";

    public string TextoKilosPiezas => $"{Resumen.Kilos.ToString("0.000", Invariante)} kg · {Resumen.Piezas} pza";

    public event EventHandler? EnfocarProducto;

    public event EventHandler? EnfocarCantidad;

    public async Task CargarAsync()
    {
        try
        {
            _catalogo = await _ejecutor.EjecutarAsync<VentaService, CatalogoVentaDto>(v => v.CatalogoParaVentaAsync());
            PedidoEdicionDto pedido;
            if (_pedidoId is { } id)
            {
                var edicion = await _ejecutor.EjecutarAsync<PedidoService, Resultado<PedidoEdicionDto>>(p => p.ParaEditarAsync(id));
                if (edicion.EsFalla)
                {
                    _alTerminar(edicion.MensajeError);
                    return;
                }

                pedido = edicion.Valor;
                ChipFolio = $"Pedido {pedido.Folio} · Pendiente";
            }
            else
            {
                var clienteInicial = _clienteInicial;
                pedido = await _ejecutor.EjecutarAsync<PedidoService, PedidoEdicionDto>(p => p.NuevoAsync(clienteInicial));
                ChipFolio = $"Pedido {pedido.Folio}";
            }

            ClienteId = pedido.ClienteId;
            Cliente = pedido.Cliente ?? "Elige al cliente (F2)";
            Lista = pedido.Lista;
            FechaEntrega = pedido.EntregaLocal.Date;
            HoraEntrega = pedido.EntregaLocal.ToString("HH:mm", Invariante);
            Nota = pedido.Nota ?? string.Empty;
            _renglones.Clear();
            _renglones.AddRange(pedido.Renglones);
            Mostrar();
            if (ClienteId is null)
            {
                await CambiarClienteAsync();
            }
            else
            {
                EnfocarProducto?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo abrir el pedido. ({error.Message})";
        }
    }

    private void Mostrar()
    {
        Renglones.Clear();
        for (var i = 0; i < _renglones.Count; i++)
        {
            Renglones.Add(new RenglonPedidoViewModel(_renglones[i], i + 1));
        }

        Resumen = PedidoService.Resumir(_renglones);
        OnPropertyChanged(nameof(TextoKilosPiezas));
    }

    /// <summary>F2: solo clientes registrados y activos (un pedido siempre es de un cliente, RN-20).</summary>
    [RelayCommand]
    private async Task CambiarClienteAsync()
    {
        // D-69: como en Ventas (D-36), el cliente solo se cambia antes de agregar productos.
        if (_renglones.Count > 0)
        {
            Mensaje = "Para cambiar de cliente, quita los productos o haz un pedido nuevo. Los precios dependen del cliente.";
            return;
        }

        var opciones = (await _ejecutor.EjecutarAsync<VentaService, IReadOnlyList<OpcionClienteDto>>(v => v.OpcionesClienteAsync()))
            .Where(o => o.ClienteId is not null)
            .ToList();
        if (opciones.Count == 0)
        {
            Mensaje = "No hay clientes registrados. Dalos de alta en Clientes.";
            return;
        }

        var elegido = await _dialogos.MostrarAsync(new ClienteVentaDialogViewModel(opciones, "¿De quién es el pedido?"));
        if (elegido?.ClienteId is { } id)
        {
            var nuevo = await _ejecutor.EjecutarAsync<PedidoService, PedidoEdicionDto>(p => p.NuevoAsync(id));
            ClienteId = nuevo.ClienteId;
            Cliente = nuevo.Cliente ?? string.Empty;
            Lista = nuevo.Lista;
            Mensaje = null;
        }

        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    partial void OnProductoTextoChanged(string value)
    {
        if (_actualizandoTexto)
        {
            return;
        }

        ProductoElegido = null;
        Sugerencias.Clear();
        if (!string.IsNullOrWhiteSpace(value))
        {
            foreach (var producto in _catalogo.Productos.Where(p => BuscadorTexto.Coincide(value, p.Nombre)).Take(8))
            {
                Sugerencias.Add(new ProductoVentaViewModel(producto));
            }
        }

        SugerenciaSeleccionada = Sugerencias.FirstOrDefault();
        Mensaje = null;
    }

    public void MoverSugerencia(int paso)
    {
        if (Sugerencias.Count == 0)
        {
            return;
        }

        var actual = SugerenciaSeleccionada is null ? -1 : Sugerencias.IndexOf(SugerenciaSeleccionada);
        SugerenciaSeleccionada = Sugerencias[Math.Clamp(actual + paso, 0, Sugerencias.Count - 1)];
    }

    public void ConfirmarProducto()
    {
        if (ProductoElegido is not null)
        {
            EnfocarCantidad?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (SugerenciaSeleccionada is { } sugerencia)
        {
            ElegirProducto(sugerencia);
            return;
        }

        Mensaje = string.IsNullOrWhiteSpace(ProductoTexto)
            ? "Escribe el nombre del producto."
            : $"No encontré \"{ProductoTexto.Trim()}\". Revisa el nombre.";
    }

    [RelayCommand]
    private void ElegirProducto(ProductoVentaViewModel producto)
    {
        _actualizandoTexto = true;
        ProductoTexto = producto.Nombre;
        _actualizandoTexto = false;
        Sugerencias.Clear();
        ProductoElegido = producto;
        EnfocarCantidad?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task AgregarAsync()
    {
        if (ClienteId is not { } clienteId)
        {
            Mensaje = "Elige primero al cliente (F2).";
            return;
        }

        if (ProductoElegido is null)
        {
            ConfirmarProducto();
            return;
        }

        if (!decimal.TryParse(CantidadTexto.Trim(), NumberStyles.Number, Invariante, out var cantidad))
        {
            Mensaje = "Escribe la cantidad, por ejemplo 2.500 kg o 3 piezas.";
            EnfocarCantidad?.Invoke(this, EventArgs.Empty);
            return;
        }

        var productoId = ProductoElegido.Producto.Id;
        var renglon = await _ejecutor.EjecutarAsync<PedidoService, Resultado<RenglonPedidoDto>>(p => p.RenglonNuevoAsync(clienteId, productoId, cantidad));
        if (renglon.EsFalla)
        {
            Mensaje = renglon.MensajeError;
            EnfocarCantidad?.Invoke(this, EventArgs.Empty);
            return;
        }

        _renglones.Add(renglon.Valor);
        Mostrar();
        _actualizandoTexto = true;
        ProductoTexto = string.Empty;
        _actualizandoTexto = false;
        ProductoElegido = null;
        CantidadTexto = string.Empty;
        Mensaje = null;
        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void QuitarRenglon(RenglonPedidoViewModel renglon)
    {
        _renglones.RemoveAt(renglon.Numero - 1);
        Mostrar();
    }

    [RelayCommand]
    private async Task RepetirUltimoAsync()
    {
        if (ClienteId is not { } clienteId)
        {
            Mensaje = "Elige primero al cliente (F2).";
            return;
        }

        var repetido = await _ejecutor.EjecutarAsync<PedidoService, Resultado<IReadOnlyList<RenglonPedidoDto>>>(p => p.RepetirUltimoAsync(clienteId));
        if (repetido.EsFalla)
        {
            Mensaje = repetido.MensajeError;
            return;
        }

        _renglones.AddRange(repetido.Valor);
        Mostrar();
    }

    private bool PuedeGuardar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        if (ClienteId is not { } clienteId)
        {
            Mensaje = "Elige al cliente del pedido (F2).";
            return;
        }

        if (FechaEntrega is not { } fecha || !TimeSpan.TryParseExact(HoraEntrega.Trim(), [@"hh\:mm", @"h\:mm"], Invariante, out var hora) || hora >= TimeSpan.FromDays(1))
        {
            Mensaje = "Escribe la fecha y la hora de entrega, por ejemplo 07:30.";
            return;
        }

        var borrador = new PedidoBorrador(
            _pedidoId, clienteId, fecha.Date + hora, Nota,
            _renglones.Select(r => new RenglonBorrador(r.Id, r.ProductoId, r.Cantidad.Valor)).ToList());
        Ocupado = true;
        try
        {
            var guardado = await _ejecutor.EjecutarAsync<PedidoService, Resultado<Dominio.Valores.Folio>>(p => p.GuardarAsync(borrador));
            if (guardado.EsFalla)
            {
                Mensaje = guardado.MensajeError;
                return;
            }

            _alTerminar(EsNuevo ? $"Pedido {guardado.Valor} guardado." : $"Cambios del pedido {guardado.Valor} guardados.");
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo guardar el pedido. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Salir() => _alTerminar(null);

    /// <summary>07c: cancelar el pedido con motivo (RF-31).</summary>
    [RelayCommand]
    private async Task CancelarPedidoAsync()
    {
        if (_pedidoId is not { } id)
        {
            return;
        }

        var resumen = await _ejecutor.EjecutarAsync<PedidoService, Resultado<PedidoResumenDto>>(p => p.ResumenAsync(id));
        if (resumen.EsFalla)
        {
            Mensaje = resumen.MensajeError;
            return;
        }

        if (await _dialogos.MostrarAsync(new CancelarPedidoDialogViewModel(_ejecutor, resumen.Valor)))
        {
            _alTerminar($"Pedido {resumen.Valor.Folio} cancelado.");
        }
    }
}
