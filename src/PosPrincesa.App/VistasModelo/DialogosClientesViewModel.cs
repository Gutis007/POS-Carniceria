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

// ============ 05b / 05c Editar o nuevo cliente ============

/// <summary>
/// Pantallas 05b y 05c. Todos editan nombre, tipo, teléfono y nota; el límite y el plazo solo el
/// Dueño (RN-22): para el Cajero se ven bloqueados con "Solo el dueño". Devuelve el Id guardado.
/// </summary>
public sealed partial class ClienteEditorDialogViewModel : DialogoViewModel<int?>, ICargable
{
    private readonly IEjecutorServicios _ejecutor;
    private readonly ClienteDetalleDto? _cliente;

    public ClienteEditorDialogViewModel(IEjecutorServicios ejecutor, ClienteDetalleDto? cliente, bool puedeCambiarCredito)
    {
        _ejecutor = ejecutor;
        _cliente = cliente;
        PuedeCambiarCredito = puedeCambiarCredito;
        Nombre = cliente?.Nombre ?? string.Empty;
        Telefono = cliente?.Telefono ?? string.Empty;
        Nota = cliente?.Nota ?? string.Empty;
        LimiteTexto = (cliente?.LimiteCredito ?? Dinero.Cero).Valor.ToString("N2", CultureInfo.InvariantCulture);
        PlazoTexto = (cliente?.PlazoDias ?? 0).ToString(CultureInfo.InvariantCulture);
    }

    public bool EsNuevo => _cliente is null;

    public string Titulo => EsNuevo ? "Nuevo cliente" : "Editar cliente";

    public string TextoGuardar => EsNuevo ? "Guardar cliente" : "Guardar cambios";

    public bool PuedeCambiarCredito { get; }

    public ObservableCollection<OpcionViewModel> Tipos { get; } = [];

    [ObservableProperty]
    private string _nombre;

    [ObservableProperty]
    private string _telefono;

    [ObservableProperty]
    private string _nota;

    [ObservableProperty]
    private string _limiteTexto;

    [ObservableProperty]
    private string _plazoTexto;

    [ObservableProperty]
    private string _textoLista = "Elige el tipo para asignar su lista de precios.";

    [ObservableProperty]
    private string? _mensaje;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    private bool _ocupado;

    public async Task CargarAsync()
    {
        var tipos = await _ejecutor.EjecutarAsync<ClienteService, IReadOnlyList<TipoClienteOpcionDto>>(c => c.TiposClienteAsync());
        Tipos.Clear();
        foreach (var tipo in tipos)
        {
            Tipos.Add(new OpcionViewModel(tipo.Nombre, tipo) { Seleccionado = tipo.Id == _cliente?.TipoClienteId });
        }

        if (Tipos.FirstOrDefault(t => t.Seleccionado) is { } elegido)
        {
            ElegirTipo(elegido);
        }
    }

    [RelayCommand]
    private void ElegirTipo(OpcionViewModel tipo)
    {
        OpcionViewModel.Elegir(Tipos, tipo);
        TextoLista = $"Usa: {((TipoClienteOpcionDto)tipo.Valor!).Lista}.";
    }

    private bool PuedeGuardar() => !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        if (Tipos.FirstOrDefault(t => t.Seleccionado)?.Valor is not TipoClienteOpcionDto tipo)
        {
            Mensaje = "Elige el tipo de cliente.";
            return;
        }

        if (!LectorDinero.Intentar(LimiteTexto, out var limite))
        {
            Mensaje = "Escribe el límite de crédito en pesos, por ejemplo 5000.";
            return;
        }

        if (!int.TryParse(PlazoTexto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var plazo))
        {
            Mensaje = "Escribe el plazo en días, por ejemplo 7.";
            return;
        }

        var datos = new ClienteEdicion(_cliente?.Id, Nombre, tipo.Id, Telefono, Nota, limite, plazo);
        Ocupado = true;
        try
        {
            var guardado = await _ejecutor.EjecutarAsync<ClienteService, Resultado<int>>(c => c.GuardarAsync(datos));
            if (guardado.EsFalla)
            {
                Mensaje = guardado.MensajeError;
                return;
            }

            Cerrar(guardado.Valor);
        }
        catch (Exception error)
        {
            Mensaje = $"No se pudo guardar el cliente. ({error.Message})";
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(null);
}

// ============ 05d Dar de baja ============

/// <summary>Pantalla 05d (RN-20): muestra lo que se revisó; si hay saldo o pedidos, no deja dar de baja.</summary>
public sealed partial class BajaClienteDialogViewModel(IEjecutorServicios ejecutor, int clienteId, RevisionBajaDto revision) : DialogoViewModel<bool>
{
    public RevisionBajaDto Revision { get; } = revision;

    public string Titulo => $"Dar de baja a {Revision.Cliente}";

    public string TextoSaldo => Revision.Saldo.EsCero ? $"✓ Saldo pendiente: {Revision.Saldo}" : $"✕ Saldo pendiente: {Revision.Saldo}";

    public string TextoPedidos => Revision.PedidosPendientes == 0
        ? "✓ Sin pedidos pendientes"
        : $"✕ {Revision.PedidosPendientes} pedido(s) pendiente(s)";

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private string? _mensaje = revision.Motivo;

    [RelayCommand]
    private async Task DarDeBajaAsync()
    {
        var motivo = Motivo;
        var baja = await ejecutor.EjecutarAsync<ClienteService, Resultado>(c => c.DarDeBajaAsync(clienteId, motivo));
        if (baja.EsFalla)
        {
            Mensaje = baja.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}

// ============ 05f Clientes dados de baja ============

public sealed class ClienteBajaViewModel(ClienteBajaDto cliente)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");

    public ClienteBajaDto Cliente { get; } = cliente;

    public string Nombre => Cliente.Nombre;

    public string Telefono => Cliente.Telefono is null ? string.Empty : $"Tel. {Cliente.Telefono}";

    public string Tipo => Cliente.TipoCliente;

    public string Fecha => Cliente.FechaBajaLocal?.ToString("d MMM yyyy", Espanol).Replace(".", string.Empty, StringComparison.Ordinal) ?? "—";

    public string PorQuien => Cliente.PorQuien is null ? string.Empty : $"por {Cliente.PorQuien}";

    public string Motivo => Cliente.Motivo ?? "—";
}

/// <summary>Pantalla 05f. Reactivar solo el Dueño (RN-20). Devuelve true si reactivó a alguien.</summary>
public sealed partial class ClientesBajaDialogViewModel(IEjecutorServicios ejecutor, bool puedeReactivar) : DialogoViewModel<bool>, ICargable
{
    private bool _reactivo;

    public bool PuedeReactivar { get; } = puedeReactivar;

    public ObservableCollection<ClienteBajaViewModel> Clientes { get; } = [];

    [ObservableProperty]
    private string _cuenta = "0";

    [ObservableProperty]
    private string? _mensaje;

    public async Task CargarAsync()
    {
        var lista = await ejecutor.EjecutarAsync<ClienteService, IReadOnlyList<ClienteBajaDto>>(c => c.DadosDeBajaAsync());
        Clientes.Clear();
        foreach (var cliente in lista)
        {
            Clientes.Add(new ClienteBajaViewModel(cliente));
        }

        Cuenta = Clientes.Count.ToString(CultureInfo.InvariantCulture);
        Mensaje = Clientes.Count == 0 ? "No hay clientes dados de baja." : null;
    }

    [RelayCommand]
    private async Task ReactivarAsync(ClienteBajaViewModel cliente)
    {
        var id = cliente.Cliente.Id;
        var resultado = await ejecutor.EjecutarAsync<ClienteService, Resultado>(c => c.ReactivarAsync(id));
        if (resultado.EsFalla)
        {
            Mensaje = resultado.MensajeError;
            return;
        }

        _reactivo = true;
        await CargarAsync();
    }

    [RelayCommand]
    private void Cerrar() => Cerrar(_reactivo);
}

// ============ 05g Agregar precio especial ============

/// <summary>Pantalla 05g (RF-14): solo el Dueño. Muestra el precio normal y el de su lista para comparar.</summary>
public sealed partial class PrecioEspecialDialogViewModel : DialogoViewModel<bool>
{
    private readonly IEjecutorServicios _ejecutor;
    private readonly int _clienteId;

    public PrecioEspecialDialogViewModel(IEjecutorServicios ejecutor, ClienteDetalleDto cliente, IReadOnlyList<ProductoPrecioEspecialDto> productos)
    {
        _ejecutor = ejecutor;
        _clienteId = cliente.Id;
        Subtitulo = $"{cliente.Nombre} · {cliente.Lista.ToLowerInvariant()}";
        Productos = productos;
        TipoCliente = cliente.TipoCliente;
        YaTiene = cliente.PreciosEspeciales.Count == 0
            ? null
            : "Precios especiales que ya tiene: " + string.Join(", ", cliente.PreciosEspeciales.Select(p => $"{p.Producto} {p.Precio} (lista {p.PrecioLista})"));
        Producto = productos.FirstOrDefault(p => p.PrecioEspecial is null) ?? productos.FirstOrDefault();
    }

    public string Subtitulo { get; }

    public string TipoCliente { get; }

    public string? YaTiene { get; }

    public IReadOnlyList<ProductoPrecioEspecialDto> Productos { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoNormal), nameof(TextoLista), nameof(Unidad))]
    private ProductoPrecioEspecialDto? _producto;

    [ObservableProperty]
    private string _precioTexto = string.Empty;

    [ObservableProperty]
    private string? _comparacion;

    [ObservableProperty]
    private string? _mensaje;

    public string Unidad => Producto?.Unidad == UnidadVenta.Pieza ? "pza" : "kg";

    public string TextoNormal => Producto is null ? string.Empty : $"{Producto.PrecioNormal} / {Unidad}";

    public string TextoLista => Producto is null ? string.Empty : $"{Producto.PrecioLista} / {Unidad}";

    partial void OnProductoChanged(ProductoPrecioEspecialDto? value)
    {
        PrecioTexto = value?.PrecioEspecial?.Valor.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty;
        Comparar();
    }

    partial void OnPrecioTextoChanged(string value) => Comparar();

    private void Comparar()
    {
        Mensaje = null;
        if (Producto is null || !LectorDinero.Intentar(PrecioTexto, out var precio) || !precio.EsPositivo)
        {
            Comparacion = null;
            return;
        }

        var c = ClienteService.Comparar(Producto.PrecioLista, precio);
        var unidad = Producto.Unidad == UnidadVenta.Pieza ? "pieza" : "kilo";
        var signo = c.Porcentaje.ToString("+0.0;−0.0;0", CultureInfo.InvariantCulture);
        Comparacion = c.Diferencia.EsCero
            ? "Igual que su lista."
            : c.Diferencia.EsPositivo
                ? $"{c.Diferencia} menos por {unidad} que su lista ({signo} %)"
                : $"{-c.Diferencia} más por {unidad} que su lista ({signo} %)";
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (Producto is null)
        {
            Mensaje = "Elige el producto.";
            return;
        }

        if (!LectorDinero.Intentar(PrecioTexto, out var precio))
        {
            Mensaje = "Escribe el precio en pesos, por ejemplo 200.";
            return;
        }

        var productoId = Producto.ProductoId;
        var guardado = await _ejecutor.EjecutarAsync<ClienteService, Resultado>(c => c.GuardarPrecioEspecialAsync(_clienteId, productoId, precio));
        if (guardado.EsFalla)
        {
            Mensaje = guardado.MensajeError;
            return;
        }

        Cerrar(true);
    }

    [RelayCommand]
    private void Cancelar() => Cerrar(false);
}
