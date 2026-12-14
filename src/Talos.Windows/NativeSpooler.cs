using System.ComponentModel;
using System.Runtime.InteropServices;
using Talos.Core;

namespace Talos.Windows;

// Consulta direta ao Spooler, sem execução de comandos externos.
public static class NativeSpooler
{
    private const uint PrinterEnumLocal = 0x2;
    private const uint PrinterEnumConnections = 0x4;
    [DllImport("winspool.drv", EntryPoint = "EnumPrintersW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumPrinters(uint flags, string? name, uint level, IntPtr buffer, uint size,
        out uint needed, out uint returned);
    [DllImport("winspool.drv", EntryPoint = "EnumPortsW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumPorts(string? server, uint level, IntPtr buffer, uint size,
        out uint needed, out uint returned);
    [DllImport("winspool.drv", EntryPoint = "GetDefaultPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDefaultPrinter(IntPtr buffer, ref uint length);
    [DllImport("winspool.drv", EntryPoint = "SetDefaultPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDefaultPrinterNative(string name);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PrinterInfo2
    {
        public IntPtr ServerName, PrinterName, ShareName, PortName, DriverName, Comment, Location;
        public IntPtr DevMode, SepFile, PrintProcessor, DataType, Parameters, SecurityDescriptor;
        public uint Attributes, Priority, DefaultPriority, StartTime, UntilTime, Status, Jobs, AveragePagesPerMinute;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PortInfo2
    {
        public IntPtr PortName, MonitorName, Description;
        public uint PortType, Reserved;
    }
    private static string Str(IntPtr p) => Marshal.PtrToStringUni(p) ?? "";

    public static IReadOnlyList<PrinterInfo> Printers()
    {
        EnumPrinters(PrinterEnumLocal | PrinterEnumConnections, null, 2, IntPtr.Zero, 0, out var bytes, out _);
        if (bytes == 0) return [];
        var buffer = Marshal.AllocHGlobal(checked((int)bytes));
        try
        {
            if (!EnumPrinters(PrinterEnumLocal | PrinterEnumConnections, null, 2, buffer, bytes, out _, out var count))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            var defaultName = DefaultPrinter();
            var result = new List<PrinterInfo>();
            var stride = Marshal.SizeOf<PrinterInfo2>();
            for (var i = 0; i < count; i++)
            {
                var p = Marshal.PtrToStructure<PrinterInfo2>(IntPtr.Add(buffer, checked((int)i * stride)));
                var status = (p.Status & 0x2) != 0 ? "Error" : (p.Status & 0x80) != 0 ? "Offline" :
                    (p.Status & 0x10) != 0 ? "Sem papel" : p.Status == 0 ? "Normal" : $"0x{p.Status:X8}";
                result.Add(new(Str(p.PrinterName), Str(p.DriverName), Str(p.PortName),
                    status, Str(p.PrinterName).Equals(defaultName, StringComparison.OrdinalIgnoreCase),
                    (p.Attributes & 0x8) != 0, checked((int)p.Jobs), Str(p.ShareName)));
            }
            return result;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    public static IReadOnlyList<PortInfo> Ports()
    {
        EnumPorts(null, 2, IntPtr.Zero, 0, out var bytes, out _);
        if (bytes == 0) return [];
        var buffer = Marshal.AllocHGlobal(checked((int)bytes));
        try
        {
            if (!EnumPorts(null, 2, buffer, bytes, out _, out var count)) throw new Win32Exception(Marshal.GetLastWin32Error());
            var result = new List<PortInfo>();
            var stride = Marshal.SizeOf<PortInfo2>();
            for (var i = 0; i < count; i++)
            {
                var p = Marshal.PtrToStructure<PortInfo2>(IntPtr.Add(buffer, checked((int)i * stride)));
                result.Add(new(Str(p.PortName), Str(p.MonitorName), null, true, Str(p.Description)));
            }
            return result;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    private static string? DefaultPrinter()
    {
        uint length = 0;
        GetDefaultPrinter(IntPtr.Zero, ref length);
        if (length == 0) return null;
        var buffer = Marshal.AllocHGlobal(checked((int)length * sizeof(char)));
        try { return GetDefaultPrinter(buffer, ref length) ? Marshal.PtrToStringUni(buffer) : null; }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    public static void SetDefaultPrinter(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Impressora obrigatória.");
        if (!SetDefaultPrinterNative(name)) throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
