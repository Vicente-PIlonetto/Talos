namespace Talos.Core;

public static class PortValidation
{
    public static void ValidateTcp(string name, string host, int port)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128 || name.Any(c => c is '\\' or '/' or '"' or '\r' or '\n'))
            throw new ArgumentException("Nome de porta TCP/IP inválido.", nameof(name));
        if (string.IsNullOrWhiteSpace(host) || host.Length > 253 || host.Any(char.IsWhiteSpace))
            throw new ArgumentException("Host inválido.", nameof(host));
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
    }
    public static bool IsUsed(string name, IEnumerable<PrinterInfo> printers)
        => printers.Any(p => p.Port.Split(',').Any(port => port.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)));
}
