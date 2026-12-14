using Talos.Windows;

namespace Talos.Integration.Tests;

public sealed class WindowsInventoryTests
{
    [Fact]
    public void NativeSpoolerEnumeratesWithoutError()
    {
        Assert.NotNull(NativeSpooler.Printers());
        Assert.NotNull(NativeSpooler.Ports());
    }

    [Fact]
    public async Task CapturesWindowsPrintEnvironment()
    {
        var snapshot = await new WindowsEnvironment(TimeSpan.FromSeconds(90)).CaptureAsync(CancellationToken.None);
        Assert.Equal(Environment.MachineName, snapshot.Computer);
        Assert.False(string.IsNullOrWhiteSpace(snapshot.WindowsVersion));
        Assert.False(string.IsNullOrWhiteSpace(snapshot.SpoolerStatus));
        Assert.False(string.IsNullOrWhiteSpace(snapshot.Architecture));
        Assert.DoesNotContain(snapshot.UnavailableSources, x => x.StartsWith("Impressoras:", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(snapshot.UnavailableSources, x => x.StartsWith("Portas:", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RejectsRestartOfUnrelatedDevice()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => new WindowsEnvironment().RestartDeviceAsync("PCI\\VEN_1234", CancellationToken.None));
    }
}
