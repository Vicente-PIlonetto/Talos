using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Talos.Core;

public sealed record NetworkResult(string Host, int Port, string[] Addresses, bool TcpConnected, bool? PingResponded,
    string Detail);
public interface INetworkTransport
{
    Task<IPAddress[]> ResolveAsync(string host, CancellationToken ct);
    Task<bool> ConnectAsync(string host, int port, CancellationToken ct);
    Task<bool?> PingAsync(string host, CancellationToken ct);
}
public sealed class NativeNetworkTransport : INetworkTransport
{
    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken ct) => Dns.GetHostAddressesAsync(host, ct);
    public async Task<bool> ConnectAsync(string host, int port, CancellationToken ct)
    {
        using var client = new TcpClient();
        try { await client.ConnectAsync(host, port, ct); return true; }
        catch (SocketException) { return false; }
    }
    public async Task<bool?> PingAsync(string host, CancellationToken ct)
    {
        using var ping = new Ping();
        try { return (await ping.SendPingAsync(host, 1500).WaitAsync(ct)).Status == IPStatus.Success; }
        catch (Exception ex) when (ex is PingException or SocketException) { return null; }
    }
}
public sealed class NetworkDiagnostics(INetworkTransport transport)
{
    public async Task<NetworkResult> RunAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Length > 253 || host.Any(char.IsWhiteSpace)) throw new ArgumentException("Host inválido.");
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(2)) throw new ArgumentOutOfRangeException(nameof(timeout));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            var addresses = await transport.ResolveAsync(host, limit.Token);
            var tcp = await transport.ConnectAsync(host, port, limit.Token);
            var ping = await transport.PingAsync(host, limit.Token);
            var detail = tcp ? "Conexão TCP estabelecida." : "Conexão TCP não estabelecida.";
            if (ping == false) detail += " Sem resposta ICMP; isso não prova indisponibilidade.";
            return new(host, port, addresses.Select(a => a.ToString()).ToArray(), tcp, ping, detail);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new TimeoutException("Diagnóstico de rede excedeu o prazo."); }
    }
}
