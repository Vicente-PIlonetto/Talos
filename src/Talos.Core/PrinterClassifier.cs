namespace Talos.Core;

public static class PrinterClassifier
{
    public static ConnectionKind Classify(PrinterInfo printer)
    {
        var port = printer.Port.Trim();
        if (port.StartsWith(@"\\")) return ConnectionKind.Shared;
        if (port.Equals("PORTPROMPT:", StringComparison.OrdinalIgnoreCase) ||
            port.Equals("FILE:", StringComparison.OrdinalIgnoreCase) ||
            printer.Driver.Contains("Print to PDF", StringComparison.OrdinalIgnoreCase) ||
            printer.Driver.Contains("XPS Document Writer", StringComparison.OrdinalIgnoreCase)) return ConnectionKind.Virtual;
        if (port.StartsWith("USB", StringComparison.OrdinalIgnoreCase)) return ConnectionKind.Usb;
        if (port.StartsWith("WSD", StringComparison.OrdinalIgnoreCase) ||
            port.StartsWith("IPP", StringComparison.OrdinalIgnoreCase) ||
            port.StartsWith("IP_", StringComparison.OrdinalIgnoreCase) ||
            port.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return ConnectionKind.Network;
        if (port.StartsWith("LPT", StringComparison.OrdinalIgnoreCase) || port.StartsWith("COM", StringComparison.OrdinalIgnoreCase)) return ConnectionKind.Local;
        return ConnectionKind.Unknown;
    }
}
