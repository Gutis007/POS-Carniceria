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

/// <summary>Botón de producto de las pestañas y sugerencia del buscador (F3).</summary>
public sealed partial class ProductoVentaViewModel(ProductoVentaDto producto) : ObservableObject
{
    public ProductoVentaDto Producto { get; } = producto;

    public string Nombre => Producto.Nombre;

    public string Detalle => $"{Producto.Precio} / {(Producto.Unidad == UnidadVenta.Kilo ? "kg" : "pza")}";

    [ObservableProperty]
    private bool _seleccionado;
}

/// <summary>Pestaña de categoría; <see cref="CategoriaId"/> nulo es "★ Favoritos".</summary>
public sealed partial class PestanaVentaViewModel(string nombre, int? categoriaId, int? productos) : ObservableObject
{
    public string Nombre { get; } = nombre;

    public int? CategoriaId { get; } = categoriaId;

    public string Cuenta { get; } = productos?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    [ObservableProperty]
    private bool _seleccionado;
}

public sealed class RenglonVentaViewModel(RenglonCapturaDto renglon)
{
    public RenglonCapturaDto Renglon { get; } = renglon;

    public int Numero => Renglon.Indice + 1;

    public string Producto => Renglon.Producto;

    public string Cantidad => Renglon.Cantidad.ToString();

    public string Precio => Renglon.PrecioManual ? $"{Renglon.PrecioUnitario} (a mano)" : Renglon.PrecioUnitario.ToString();

    public string Importe => Renglon.Importe.ToString();
}

/// <summary>
/// Pantalla 03 Ventas (RF-16 a RF-27). La venta en captura vive en <see cref="VentaService"/> (D-30);
/// aquí solo se muestra lo que devuelve y se piden las acciones. Teclado primero (CLAUDE.md, sección 9).
/// </summary>
public sealed partial class VentasViewModel(IEjecutorServicios ejecutor, IDialogoService dialogos) : ObservableObject, ICargable, IRecibeEscaneo
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    private CatalogoVentaDto _catalogo = new([], []);
    private bool _actualizandoTexto;

    public ObservableCollection<PestanaVentaViewModel> Pestanas { get; } = [];

    public ObservableCollection<ProductoVentaViewModel> Botones { get; } = [];

    public ObservableCollection<ProductoVentaViewModel> Sugerencias { get; } = [];

    public ObservableCollection<RenglonVentaViewModel> Renglones { get; } = [];

    public IReadOnlyList<OpcionViewModel> Formas { get; } =
    [
        new("Efectivo", FormaPago.Efectivo) { Seleccionado = true },
        new("Tarjeta", FormaPago.Tarjeta),
        new("Transferencia", FormaPago.Transferencia),
        new("Crédito", FormaPago.Credito),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoCliente), nameof(TextoLista), nameof(TextoRenglones), nameof(TextoKilosPiezas), nameof(PuedeCambiarCliente), nameof(PuedeRepetirCompra), nameof(SurtiendoPedido), nameof(TextoPedido))]
    private EstadoVentaDto? _estado;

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
    private RenglonVentaViewModel? _renglonSeleccionado;

    [ObservableProperty]
    private string? _mensaje;

    /// <summary>Aviso informativo, por ejemplo el resultado del último cobro.</summary>
    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private bool _ocupado;

    /// <summary>Barra de estado (D-53): "Folio T-0124" y "Caja abierta desde las 08:00".</summary>
    [ObservableProperty]
    private string _textoFolio = string.Empty;

    [ObservableProperty]
    private string _textoCaja = string.Empty;

    public event EventHandler? EnfocarProducto;

    public event EventHandler? EnfocarCantidad;

    public string TextoCliente => Estado is not { HayVenta: true } ? "—" : Estado.Cliente ?? Estado.TipoCliente ?? "Sin cliente";

    public string TextoLista => Estado is not { HayVenta: true }
        ? string.Empty
        : Estado.PedidoFolio is { } folio ? $"Precios del pedido {folio}"
        : Estado.TipoCliente is null ? "Precio normal" : $"Lista de precios: {Estado.TipoCliente}";

    /// <summary>03e: esta venta surte un pedido (RF-33).</summary>
    public bool SurtiendoPedido => Estado?.PedidoFolio is not null;

    public string TextoPedido => Estado is { PedidoFolio: { } folio, PedidoEntregaLocal: { } entrega }
        ? $"{folio} · {Estado.Cliente} · entrega {PedidoFilaViewModel.TextoEntrega(entrega, DateTime.Now).ToLowerInvariant()}"
        : string.Empty;

    /// <summary>"Ver pedido" del aviso de surtir.</summary>
    [RelayCommand]
    private async Task VerPedidoAsync()
    {
        if (Estado?.PedidoId is not { } id)
        {
            return;
        }

        var resumen = await ejecutor.EjecutarAsync<PedidoService, Resultado<PedidoResumenDto>>(p => p.ResumenAsync(id));
        if (resumen.EsFalla)
        {
            Mensaje = resumen.MensajeError;
            return;
        }

        await dialogos.MostrarAsync(new VerPedidoDialogViewModel(resumen.Valor));
        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    public string TextoRenglones => (Estado?.Renglones.Count ?? 0).ToString(Invariante);

    public string TextoKilosPiezas => Estado is null
        ? "—"
        : $"{Estado.Kilos.ToString("0.000", Invariante)} kg · {Estado.Piezas.ToString(Invariante)} pza";

    public string EtiquetaCantidad => ProductoElegido?.Producto.Unidad == UnidadVenta.Pieza ? "Cantidad (pza)" : "Cantidad (kg)";

    // D-36: el cliente se elige al empezar la venta; con productos capturados ya no se cambia.
    public bool PuedeCambiarCliente => Estado is not { Renglones.Count: > 0 };

    /// <summary>RF-15: solo con un cliente registrado en la venta.</summary>
    public bool PuedeRepetirCompra => Estado is { HayVenta: true, TieneCliente: true };

    public FormaPago FormaElegida => (FormaPago)Formas.Single(f => f.Seleccionado).Valor!;

    public async Task CargarAsync()
    {
        await Intentar(async () =>
        {
            var estado = await ejecutor.EjecutarAsync<VentaService, EstadoVentaDto>(v => Task.FromResult(v.Estado()));

            // Al entrar a Ventas sin venta en captura se empieza una de mostrador (F1 sin cliente).
            if (!estado.HayVenta)
            {
                var nueva = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.NuevaVentaAsync(null, null));
                if (nueva.EsFalla)
                {
                    Mensaje = nueva.MensajeError;
                    return;
                }

                estado = nueva.Valor;
            }

            Mostrar(estado);
            await CargarCatalogoAsync();
            await CargarBarraAsync();
            EnfocarProducto?.Invoke(this, EventArgs.Empty);
        });
    }

    private async Task CargarCatalogoAsync()
    {
        _catalogo = await ejecutor.EjecutarAsync<VentaService, CatalogoVentaDto>(v => v.CatalogoParaVentaAsync());
        var elegida = Pestanas.FirstOrDefault(p => p.Seleccionado)?.CategoriaId;
        Pestanas.Clear();
        Pestanas.Add(new PestanaVentaViewModel("★ Favoritos", null, null));
        foreach (var categoria in _catalogo.Categorias)
        {
            Pestanas.Add(new PestanaVentaViewModel(categoria.Nombre, categoria.Id, categoria.Productos));
        }

        ElegirPestana(Pestanas.FirstOrDefault(p => p.CategoriaId == elegida) ?? Pestanas[0]);
    }

    [ObservableProperty]
    private string _textoRespaldo = string.Empty;

    private async Task CargarBarraAsync()
    {
        var barra = await ejecutor.EjecutarAsync<VentaService, BarraEstadoDto>(v => v.BarraEstadoAsync());
        TextoFolio = barra.SiguienteFolio.ToString();
        TextoCaja = barra.CajaAbiertaLocal is { } apertura ? $"{apertura:HH:mm}" : "sin turno";

        // D-53: "Respaldo de hoy" con el respaldo automático diario (D-87).
        var respaldo = await ejecutor.EjecutarAsync<RespaldoService, EstadoRespaldoDto>(r => r.EstadoAsync());
        TextoRespaldo = respaldo.HayDeHoy ? "listo ✓" : "pendiente";
    }

    private void Mostrar(EstadoVentaDto estado)
    {
        Estado = estado;
        var indice = RenglonSeleccionado?.Renglon.Indice;
        Renglones.Clear();
        foreach (var renglon in estado.Renglones)
        {
            Renglones.Add(new RenglonVentaViewModel(renglon));
        }

        RenglonSeleccionado = Renglones.FirstOrDefault(r => r.Renglon.Indice == indice) ?? Renglones.LastOrDefault();
    }

    [RelayCommand]
    private void ElegirPestana(PestanaVentaViewModel pestana)
    {
        foreach (var p in Pestanas)
        {
            p.Seleccionado = p == pestana;
        }

        Botones.Clear();
        var productos = pestana.CategoriaId is { } id
            ? _catalogo.Productos.Where(p => p.CategoriaId == id)
            : _catalogo.Productos.Where(p => p.Favorito);
        foreach (var producto in productos)
        {
            Botones.Add(new ProductoVentaViewModel(producto) { Seleccionado = producto.Id == ProductoElegido?.Producto.Id });
        }
    }

    // F3: el buscador busca en todo el catálogo, sin importar mayúsculas ni acentos.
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

    /// <summary>Enter en el campo Producto: toma la sugerencia marcada y pasa a Cantidad.</summary>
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
            ? "Escribe el nombre del producto o elige uno de los botones."
            : $"No encontré \"{ProductoTexto.Trim()}\". Revisa el nombre o búscalo en las pestañas.";
    }

    [RelayCommand]
    private void ElegirProducto(ProductoVentaViewModel producto)
    {
        _actualizandoTexto = true;
        ProductoTexto = producto.Nombre;
        _actualizandoTexto = false;
        Sugerencias.Clear();
        ProductoElegido = new ProductoVentaViewModel(producto.Producto);
        foreach (var boton in Botones)
        {
            boton.Seleccionado = boton.Producto.Id == producto.Producto.Id;
        }

        Mensaje = null;
        EnfocarCantidad?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Enter Agregar (RF-18): el servicio valida la cantidad (RN-12) y pone el precio (RN-01).</summary>
    [RelayCommand]
    private async Task AgregarAsync()
    {
        if (ProductoElegido is null)
        {
            ConfirmarProducto();
            return;
        }

        if (!decimal.TryParse(CantidadTexto.Trim(), NumberStyles.Number, Invariante, out var cantidad))
        {
            Mensaje = ProductoElegido.Producto.Unidad == UnidadVenta.Kilo
                ? "Escribe los kilos con punto decimal, por ejemplo 1.250."
                : "Escribe cuántas piezas, por ejemplo 2.";
            EnfocarCantidad?.Invoke(this, EventArgs.Empty);
            return;
        }

        var productoId = ProductoElegido.Producto.Id;
        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.AgregarProductoAsync(productoId, cantidad));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                EnfocarCantidad?.Invoke(this, EventArgs.Empty);
                return;
            }

            Mostrar(resultado.Valor);
            RenglonSeleccionado = Renglones.LastOrDefault();
            LimpiarCaptura();
        });
    }

    private void LimpiarCaptura()
    {
        _actualizandoTexto = true;
        ProductoTexto = string.Empty;
        _actualizandoTexto = false;
        Sugerencias.Clear();
        ProductoElegido = null;
        CantidadTexto = string.Empty;
        foreach (var boton in Botones)
        {
            boton.Seleccionado = false;
        }

        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Esc en la captura: limpia el producto y la cantidad sin tocar la venta.</summary>
    public void Escape()
    {
        Mensaje = null;
        LimpiarCaptura();
    }

    /// <summary>F3 Buscar producto.</summary>
    [RelayCommand]
    private void BuscarProducto() => EnfocarProducto?.Invoke(this, EventArgs.Empty);

    /// <summary>Supr Quitar renglón (RF-23): antes de cobrar no pide autorización.</summary>
    [RelayCommand]
    private async Task QuitarRenglonAsync()
    {
        if (RenglonSeleccionado is not { } renglon)
        {
            Mensaje = "Elige en la tabla el renglón que quieres quitar.";
            return;
        }

        var indice = renglon.Renglon.Indice;
        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => Task.FromResult(v.QuitarRenglon(indice)));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            RenglonSeleccionado = null;
            Mostrar(resultado.Valor);
        });
    }

    /// <summary>RF-15, D-102: carga los renglones de la última compra del cliente con los precios de hoy.</summary>
    [RelayCommand]
    private async Task RepetirCompraAsync()
    {
        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<CompraRepetidaDto>>(v => v.RepetirUltimaCompraAsync());
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            var repetida = resultado.Valor;
            Mostrar(repetida.Estado);
            Mensaje = repetida.Omitidos.Count == 0 ? null : $"Del ticket {repetida.Folio} no se agregó, porque ya no se vende así: {string.Join(", ", repetida.Omitidos)}.";
            Aviso = repetida.Omitidos.Count == 0 ? $"Se cargó la última compra (ticket {repetida.Folio}) con los precios de hoy. Revisa las cantidades." : null;
            LimpiarCaptura();
        });
    }

    /// <summary>D-100: el lector de código de barras agrega 1 pieza; si ya está en la venta, suma 1 a su renglón.</summary>
    public async Task EscanearAsync(string codigo)
    {
        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.AgregarPorCodigoAsync(codigo));
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Mensaje = null;
            Mostrar(resultado.Valor);
            LimpiarCaptura();
        });
    }

    /// <summary>D-101: botón + del renglón seleccionado (solo por pieza).</summary>
    [RelayCommand]
    private Task MasPiezaAsync() => AjustarPiezasAsync(1);

    /// <summary>D-101: botón − del renglón seleccionado; en 1 pieza pregunta si se quita el artículo.</summary>
    [RelayCommand]
    private Task MenosPiezaAsync() => AjustarPiezasAsync(-1);

    private async Task AjustarPiezasAsync(int cambio)
    {
        if (RenglonSeleccionado is not { } renglon)
        {
            Mensaje = "Elige en la tabla el renglón que quieres cambiar.";
            return;
        }

        var indice = renglon.Renglon.Indice;
        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.AjustarPiezasAsync(indice, cambio));
            if (resultado.EsExito)
            {
                Mensaje = null;
                Mostrar(resultado.Valor);
                return;
            }

            if (resultado.Errores[0].Codigo != CodigosVenta.QuitarUltimaPieza)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            if (await dialogos.MostrarAsync(new ConfirmacionDialogViewModel("Eliminar artículo", resultado.MensajeError, "Sí, eliminar")))
            {
                await QuitarRenglonAsync();
            }
        });
    }

    [RelayCommand]
    private void ElegirForma(OpcionViewModel forma)
    {
        OpcionViewModel.Elegir(Formas, forma);
        OnPropertyChanged(nameof(FormaElegida));
    }

    /// <summary>F1 Nueva venta: si la venta actual tiene productos, descartarla pide el PIN del dueño (D-50).</summary>
    [RelayCommand]
    private async Task NuevaVentaAsync()
    {
        if (Estado is { Renglones.Count: > 0 })
        {
            await CancelarVentaAsync();
            return;
        }

        await EmpezarVentaAsync(null, null);
    }

    /// <summary>F2 Cliente (RF-17). D-36: solo antes de capturar productos.</summary>
    [RelayCommand]
    private async Task CambiarClienteAsync()
    {
        if (!PuedeCambiarCliente)
        {
            Mensaje = "Para cambiar de cliente, cancela esta venta y empieza otra. Los precios ya capturados no cambian.";
            return;
        }

        await Intentar(async () =>
        {
            var opciones = await ejecutor.EjecutarAsync<VentaService, IReadOnlyList<OpcionClienteDto>>(v => v.OpcionesClienteAsync());
            var elegida = await dialogos.MostrarAsync(new ClienteVentaDialogViewModel(opciones));
            if (elegida is not null)
            {
                await EmpezarVentaAsync(elegida.ClienteId, elegida.TipoClienteId);
            }
        });
        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    private async Task EmpezarVentaAsync(int? clienteId, int? tipoClienteId)
    {
        await Intentar(async () =>
        {
            var nueva = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.NuevaVentaAsync(clienteId, tipoClienteId));
            if (nueva.EsFalla)
            {
                Mensaje = nueva.MensajeError;
                return;
            }

            await MostrarVentaNuevaAsync(nueva.Valor);
        });
    }

    private async Task MostrarVentaNuevaAsync(EstadoVentaDto estado)
    {
        Mostrar(estado);
        ElegirForma(Formas[0]);
        LimpiarCaptura();

        // Los botones muestran el precio del nuevo cliente (RN-01).
        await CargarCatalogoAsync();
        await CargarBarraAsync();
    }

    /// <summary>
    /// Cancelar venta (D-50, Q-21): la venta sin cobrar se descarta con el PIN del dueño. No se había
    /// guardado nada (D-30); la autorización, concedida o negada, queda en la bitácora.
    /// </summary>
    [RelayCommand]
    private async Task CancelarVentaAsync()
    {
        if (Estado is not { Renglones.Count: > 0 } estado)
        {
            Mensaje = "No hay productos que cancelar.";
            return;
        }

        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.CancelarCapturaAsync(null));
            if (resultado.EsFalla && resultado.Errores.Any(e => e.Codigo == CodigosVenta.CancelarCapturaRequiereAutorizacion))
            {
                var texto = estado.Renglones.Count == 1 ? "1 producto" : $"{estado.Renglones.Count} productos";
                var autorizo = await dialogos.MostrarAsync(new AutorizacionDialogViewModel(
                    ejecutor,
                    $"Cancelar una venta sin cobrar de {texto} por {estado.Total}.",
                    AccionBitacora.VentaSinCobrarCancelada,
                    $"{texto}, {estado.Total}, cliente {TextoCliente}",
                    [("Cliente", TextoCliente), ("Total", estado.Total.ToString())]));
                if (autorizo is null)
                {
                    Mensaje = "La venta sigue en captura: no se autorizó cancelarla.";
                    return;
                }

                var duenoId = autorizo.DuenoId;
                resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.CancelarCapturaAsync(duenoId));
            }

            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            await MostrarVentaNuevaAsync(resultado.Valor);
            Aviso = "Venta cancelada. No se guardó nada.";
        });
        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>F5 Descuento (RF-19, RN-04): si pasa del límite, pide el PIN del Dueño.</summary>
    [RelayCommand]
    private async Task DescuentoAsync()
    {
        if (Estado is not { Renglones.Count: > 0 } estado)
        {
            Mensaje = "Agrega productos antes de poner un descuento.";
            return;
        }

        var solicitud = await dialogos.MostrarAsync(new DescuentoDialogViewModel(estado.Subtotal, estado.Descuento.EsCero ? null : estado.MotivoDescuento));
        if (solicitud is null)
        {
            EnfocarProducto?.Invoke(this, EventArgs.Empty);
            return;
        }

        await Intentar(async () =>
        {
            if (solicitud.Quitar)
            {
                var quitado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => Task.FromResult(v.QuitarDescuento()));
                if (quitado.EsExito)
                {
                    Mostrar(quitado.Valor);
                }

                return;
            }

            var pedido = solicitud.Solicitud!;
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.AplicarDescuentoAsync(pedido, null));
            if (resultado.EsFalla && resultado.Errores.Any(e => e.Codigo == CodigosVenta.DescuentoRequiereAutorizacion))
            {
                var autorizo = await dialogos.MostrarAsync(new AutorizacionDialogViewModel(
                    ejecutor,
                    resultado.MensajeError,
                    AccionBitacora.DescuentoAutorizado,
                    $"Descuento: {pedido.Motivo}",
                    [("Total sin descuento", estado.Subtotal.ToString()), ("Motivo", pedido.Motivo)]));
                if (autorizo is null)
                {
                    Mensaje = "El descuento no se aplicó: no se autorizó.";
                    return;
                }

                resultado = await ejecutor.EjecutarAsync<VentaService, Resultado<EstadoVentaDto>>(v => v.AplicarDescuentoAsync(pedido, autorizo.DuenoId));
            }

            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Mostrar(resultado.Valor);
        });
        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>F12 Cobrar (RF-21): abre la ventana de la forma de pago elegida.</summary>
    [RelayCommand]
    private async Task CobrarAsync()
    {
        if (Estado is not { Renglones.Count: > 0 } estado)
        {
            Mensaje = "Agrega al menos un producto antes de cobrar.";
            return;
        }

        CobroDto? cobro;
        if (FormaElegida == FormaPago.Credito)
        {
            var credito = await ejecutor.EjecutarAsync<VentaService, Resultado<CreditoVentaDto>>(v => v.EvaluarCreditoAsync());
            if (credito.EsFalla)
            {
                Mensaje = credito.MensajeError;
                return;
            }

            cobro = await dialogos.MostrarAsync(new VentaCreditoDialogViewModel(ejecutor, dialogos, credito.Valor));
        }
        else
        {
            cobro = await dialogos.MostrarAsync(new CobroDialogViewModel(ejecutor, estado, FormaElegida));
        }

        if (cobro is null)
        {
            EnfocarProducto?.Invoke(this, EventArgs.Empty);
            return;
        }

        // 03f (RF-29): si la impresora falló, la ventana lo dice y muestra el cambio; si no, "Venta cobrada".
        var siguiente = SiguientePaso.NuevaVenta;
        if (cobro.AvisoImpresion is not null)
        {
            await dialogos.MostrarAsync(new ErrorImpresoraDialogViewModel(ejecutor, cobro));
        }
        else
        {
            siguiente = await dialogos.MostrarAsync(new VentaCobradaDialogViewModel(cobro, estado));
        }
        Aviso = $"Venta {cobro.Folio} cobrada: {cobro.Total} en {VentaService.Texto(cobro.FormaPago)}.";
        ElegirForma(Formas[0]);
        await EmpezarVentaAsync(null, null);
        if (siguiente == SiguientePaso.Reimprimir)
        {
            await TicketAsync();
        }
    }

    /// <summary>F9 (D-55): tickets del turno, para reimprimir o cancelar una venta cobrada.</summary>
    [RelayCommand]
    private async Task TicketsAsync()
    {
        if (await dialogos.MostrarAsync(new TicketsTurnoDialogViewModel(ejecutor, dialogos)))
        {
            await CargarBarraAsync();
        }

        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Corregir renglón (RF-20, RF-23): Enter sobre la tabla o su botón.</summary>
    [RelayCommand]
    private async Task CorregirRenglonAsync()
    {
        if (RenglonSeleccionado is not { } fila)
        {
            Mensaje = "Elige en la tabla el renglón que quieres corregir.";
            return;
        }

        var estado = await dialogos.MostrarAsync(new EditarRenglonDialogViewModel(ejecutor, dialogos, fila.Renglon));
        if (estado is not null)
        {
            Mostrar(estado);
        }

        EnfocarProducto?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>"Reimprimir ticket" de la ventana Venta cobrada: la última venta, sin abrir la lista (P-09).</summary>
    private async Task TicketAsync()
    {
        await Intentar(async () =>
        {
            var resultado = await ejecutor.EjecutarAsync<VentaService, Resultado>(v => v.ReimprimirUltimaAsync());
            if (resultado.EsFalla)
            {
                Mensaje = resultado.MensajeError;
                return;
            }

            Aviso = "Ticket enviado a la impresora.";
        });
    }

    private async Task Intentar(Func<Task> accion)
    {
        Ocupado = true;
        try
        {
            await accion();
        }
        catch (Exception error)
        {
            Mensaje = $"Algo falló. Lo ya cobrado está guardado. Inténtalo otra vez. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    partial void OnMensajeChanged(string? value)
    {
        if (value is not null)
        {
            Aviso = null;
        }
    }
}
