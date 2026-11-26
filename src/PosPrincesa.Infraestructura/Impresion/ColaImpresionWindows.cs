using System.ComponentModel;
using System.Runtime.InteropServices;

namespace PosPrincesa.Infraestructura.Impresion;

/// <summary>Envío de bytes sin procesar a una impresora instalada en Windows.</summary>
public interface IColaImpresion
{
    IReadOnlyList<string> Impresoras();

    /// <summary>null si la impresora está lista; si no, qué le pasa en lenguaje cotidiano.</summary>
    string? Problema(string impresora);

    void Enviar(string impresora, string documento, byte[] datos);
}

/// <summary>
/// D-84: la cola de impresión de Windows (winspool) con datos RAW, como piden las impresoras térmicas
/// ESC/POS que se instalan con su driver USB. No hace llamadas de red: la impresora es local.
/// </summary>
public sealed partial class ColaImpresionWindows : IColaImpresion
{
    private const int EnumLocales = 0x2;
    private const int EnumConexiones = 0x4;

    // PRINTER_STATUS_*: pausada, error, sin papel, atorada, fuera de línea, tapa abierta, sin tóner o no disponible.
    private const uint EstadoPausada = 0x1;
    private const uint EstadoError = 0x2;
    private const uint EstadoAtorada = 0x8;
    private const uint EstadoSinPapel = 0x10;
    private const uint EstadoFueraDeLinea = 0x80;
    private const uint EstadoNoDisponible = 0x1000;
    private const uint EstadoTapaAbierta = 0x400000;
    private const uint AtributoTrabajarSinConexion = 0x400;

    public IReadOnlyList<string> Impresoras()
    {
        EnumPrinters(EnumLocales | EnumConexiones, null, 4, IntPtr.Zero, 0, out var necesarios, out _);
        if (necesarios == 0)
        {
            return [];
        }

        var bufer = Marshal.AllocHGlobal(necesarios);
        try
        {
            if (!EnumPrinters(EnumLocales | EnumConexiones, null, 4, bufer, necesarios, out _, out var cuantas))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            var tamano = Marshal.SizeOf<InfoImpresora4>();
            var nombres = new List<string>();
            for (var i = 0; i < cuantas; i++)
            {
                var info = Marshal.PtrToStructure<InfoImpresora4>(bufer + (i * tamano));
                if (Marshal.PtrToStringUni(info.Nombre) is { Length: > 0 } nombre)
                {
                    nombres.Add(nombre);
                }
            }

            return nombres.Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        finally
        {
            Marshal.FreeHGlobal(bufer);
        }
    }

    public string? Problema(string impresora)
    {
        if (!OpenPrinter(impresora, out var manejador, IntPtr.Zero))
        {
            return $"No encontré la impresora \"{impresora}\" en Windows. Revisa que esté instalada o elígela otra vez en Ajustes.";
        }

        try
        {
            GetPrinter(manejador, 2, IntPtr.Zero, 0, out var necesarios);
            if (necesarios == 0)
            {
                return null;
            }

            var bufer = Marshal.AllocHGlobal(necesarios);
            try
            {
                if (!GetPrinter(manejador, 2, bufer, necesarios, out _))
                {
                    return null;
                }

                var info = Marshal.PtrToStructure<InfoImpresora2>(bufer);
                return info switch
                {
                    { Estado: var e } when (e & EstadoSinPapel) != 0 => "La impresora no tiene papel.",
                    { Estado: var e } when (e & EstadoTapaAbierta) != 0 => "La tapa de la impresora está abierta.",
                    { Estado: var e } when (e & EstadoAtorada) != 0 => "El papel se atoró en la impresora.",
                    { Estado: var e } when (e & (EstadoFueraDeLinea | EstadoNoDisponible)) != 0 => "La impresora está apagada o desconectada.",
                    { Atributos: var a } when (a & AtributoTrabajarSinConexion) != 0 => "Windows tiene la impresora en \"Usar impresora sin conexión\".",
                    { Estado: var e } when (e & (EstadoError | EstadoPausada)) != 0 => "La impresora tiene un error o está en pausa.",
                    _ => null,
                };
            }
            finally
            {
                Marshal.FreeHGlobal(bufer);
            }
        }
        finally
        {
            ClosePrinter(manejador);
        }
    }

    public void Enviar(string impresora, string documento, byte[] datos)
    {
        if (!OpenPrinter(impresora, out var manejador, IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        try
        {
            var info = new InfoDocumento { Nombre = documento, Archivo = null, TipoDatos = "RAW" };
            if (StartDocPrinter(manejador, 1, info) == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            try
            {
                StartPagePrinter(manejador);
                if (!WritePrinter(manejador, datos, datos.Length, out var escritos) || escritos != datos.Length)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                EndPagePrinter(manejador);
            }
            finally
            {
                EndDocPrinter(manejador);
            }
        }
        finally
        {
            ClosePrinter(manejador);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class InfoDocumento
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Nombre = string.Empty;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? Archivo;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string TipoDatos = "RAW";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InfoImpresora4
    {
        public IntPtr Nombre;
        public IntPtr Servidor;
        public uint Atributos;
    }

    // PRINTER_INFO_2: solo se leen Atributos y Estado; los demás campos se declaran para respetar el orden.
    [StructLayout(LayoutKind.Sequential)]
    private struct InfoImpresora2
    {
        public IntPtr Servidor;
        public IntPtr Nombre;
        public IntPtr Compartido;
        public IntPtr Puerto;
        public IntPtr Driver;
        public IntPtr Comentario;
        public IntPtr Ubicacion;
        public IntPtr ModoDispositivo;
        public IntPtr ArchivoSeparador;
        public IntPtr Procesador;
        public IntPtr TipoDatos;
        public IntPtr Parametros;
        public IntPtr Seguridad;
        public uint Atributos;
        public uint Prioridad;
        public uint PrioridadPredeterminada;
        public uint Inicio;
        public uint Fin;
        public uint Estado;
        public uint Trabajos;
        public uint PromedioPaginas;
    }

    [DllImport("winspool.drv", EntryPoint = "EnumPrintersW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EnumPrinters(int flags, string? nombre, int nivel, IntPtr bufer, int tamano, out int necesarios, out int devueltas);

    [DllImport("winspool.drv", EntryPoint = "OpenPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string nombre, out IntPtr manejador, IntPtr predeterminado);

    [DllImport("winspool.drv", EntryPoint = "GetPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetPrinter(IntPtr manejador, int nivel, IntPtr bufer, int tamano, out int necesarios);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr manejador);

    [DllImport("winspool.drv", EntryPoint = "StartDocPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int StartDocPrinter(IntPtr manejador, int nivel, [In] InfoDocumento documento);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr manejador);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr manejador);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr manejador);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr manejador, byte[] datos, int cuantos, out int escritos);
}
