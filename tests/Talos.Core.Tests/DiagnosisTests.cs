using Talos.Core;

namespace Talos.Core.Tests;

public class DiagnosisTests
{
    [Theory]
    [InlineData("USB\\VID_1FC9&PID_2016\\9D90066D3531", "1FC9", "2016")]
    [InlineData("usb\\vid_abcd&pid_0001\\1", "ABCD", "0001")]
    [InlineData("USBPRINT\\PRINTERPOS-80", null, null)]
    public void VidPid(string id, string? vid, string? pid)
        => Assert.Equal((vid, pid), UsbIdentity.Parse(id));

    [Fact]
    public void Pos80cFixtureDetectsWrongPortAndMissingChildWithoutTouchingOtherQueues()
    {
        var findings = DiagnosisService.Analyze(Fixtures.Pos80c());
        Assert.Contains(findings, f => f.Code == "PORT_MISMATCH" && f.Device == "POS-80C");
        Assert.Contains(findings, f => f.Code == "USBPRINT_CHILD_MISSING");
        Assert.Contains(findings, f => f.Code == "USB_PORT_NOT_ENUMERATED" && f.Evidence == "USB001");
        Assert.DoesNotContain(findings, f => f.Device is "Epson L3250" or "Argox OS-214 Plus" && f.Severity == Severity.Error);
    }

    [Fact]
    public void SharedPortAloneIsNotAConflict()
    {
        var snapshot = Fixtures.Pos80c() with { Printers =
            [new("A", "D", "USB001", "Normal"), new("B", "D", "USB001", "Normal")] };
        Assert.DoesNotContain(DiagnosisService.Analyze(snapshot), f => f.Code == "PORT_MISMATCH");
    }

    [Fact]
    public void DisconnectedPrinterIsNotLabeledBroken()
    {
        var snapshot = Fixtures.Pos80c() with { Devices = [Fixtures.PosDevice with { IsPresent = false }] };
        var findings = DiagnosisService.Analyze(snapshot);
        Assert.Contains(findings, f => f.Code == "USB_DISCONNECTED" && f.Severity == Severity.Unverified);
    }

    [Fact]
    public void UnavailableLogIsUnverified()
    {
        var snapshot = Fixtures.Pos80c() with { UnavailableSources = ["PrintService/Operational desativado"] };
        Assert.Contains(DiagnosisService.Analyze(snapshot), f => f.Code == "SOURCE_UNAVAILABLE" && f.Severity == Severity.Unverified);
    }

    [Fact]
    public void StoppedSpoolerAndMissingDriverAreReported()
    {
        var snapshot = Fixtures.Pos80c() with { SpoolerStatus = "Stopped", Drivers = [] };
        var findings = DiagnosisService.Analyze(snapshot);
        Assert.Contains(findings, f => f.Code == "SPOOLER_STOPPED" && f.Severity == Severity.Error);
        Assert.Contains(findings, f => f.Code == "DRIVER_MISSING" && f.Device == "POS-80C");
    }

    [Fact]
    public void UnknownUsbDeviceDoesNotTriggerPrinterRecovery()
    {
        var snapshot = Fixtures.Pos80c() with { Devices = [new("USB\\VID_0001&PID_0002\\1", "Desconhecido", null, true, null, 0)] };
        Assert.DoesNotContain(DiagnosisService.Analyze(snapshot), f => f.Code == "USBPRINT_CHILD_MISSING");
    }

    [Fact]
    public void DriverWithoutQueueIsNotAnError()
    {
        var snapshot = new Snapshot(DateTimeOffset.Now, "LAB", "Windows 11", [], [], [], [new("POS-80C", "x64")], "Running", []);
        Assert.DoesNotContain(DiagnosisService.Analyze(snapshot), f => f.Severity == Severity.Error);
    }

    [Fact]
    public void StuckJobsAndMissingAdminAreReportedWithoutMutations()
    {
        var snapshot = Fixtures.Pos80c() with { IsAdministrator = false };
        var findings = DiagnosisService.Analyze(snapshot);
        Assert.Contains(findings, f => f.Code == "JOBS_ERROR" && f.Device == "POS-80C");
        Assert.Contains(findings, f => f.Code == "ADMIN_REQUIRED_FOR_REPAIR" && f.Severity == Severity.Unverified);
    }

    [Fact]
    public async Task MissingInitialPortCanRecoverAfterReenumeration()
    {
        var snapshot = Fixtures.Pos80c() with { Ports = Fixtures.Pos80c().Ports.Where(p => p.Name != "USB001").ToArray() };
        var fake = new FakeEnvironment(snapshot) { AddMissingPort = true };
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.True(result.Success);
    }

    [Fact]
    public async Task RecoveryChangesOnlyPosAfterPortIdentityIsConfirmed()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c());
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(2), CancellationToken.None);
        Assert.True(result.Success);
        Assert.Equal(["POS-80C:USB001"], fake.PortChanges);
        Assert.Equal([Fixtures.PosDevice.InstanceId], fake.RestartedDevices);
        Assert.Equal("USB002", result.PreviousPort);
        Assert.Equal("USB001", result.FinalPort);
    }

    [Fact]
    public async Task RecoveryFailureDoesNotReassociate()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c()) { RecoverPort = false };
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromMilliseconds(1), CancellationToken.None);
        Assert.False(result.Success);
        Assert.Empty(fake.PortChanges);
        Assert.Contains(result.Steps, s => s.Name == "Porta" && !s.Success);
    }

    [Fact]
    public async Task RecoveryRejectsAnotherDevicePort()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c());
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB002", false, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.False(result.Success);
        Assert.Empty(fake.RestartedDevices);
    }

    [Fact]
    public async Task RecoveryDoesNotDeclareSuccessBeforeFinalValidation()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c()) { IgnorePortChange = true };
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.False(result.Success);
        Assert.Contains(result.Steps, s => s.Name == "Validação" && !s.Success);
    }

    [Fact]
    public async Task RestartCommandFailureStopsDependentActions()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c()) { FailRestart = true };
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.False(result.Success);
        Assert.Empty(fake.PortChanges);
        Assert.Contains(result.Steps, s => !s.Success && s.Detail.Contains("5"));
    }

    [Fact]
    public async Task TimeoutFromDeviceCommandIsRecorded()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c()) { TimeoutRestart = true };
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.False(result.Success);
        Assert.Empty(fake.PortChanges);
        Assert.Contains(result.Steps, s => s.Detail.Contains("prazo"));
    }

    [Fact]
    public async Task SpoolerFailureStopsReassociation()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c()) { FailSpooler = true };
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.False(result.Success);
        Assert.Empty(fake.PortChanges);
        Assert.Contains(result.Steps, s => s.Detail.Contains("Spooler"));
    }

    [Fact]
    public async Task DiagnosisCancellationIsPropagated()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c());
        using var cts = new CancellationTokenSource(); cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new DiagnosisService(fake).RunAsync(cts.Token));
    }

    [Fact]
    public async Task CancellationStopsBeforeMutation()
    {
        var fake = new FakeEnvironment(Fixtures.Pos80c());
        using var cts = new CancellationTokenSource(); cts.Cancel();
        var result = await new RecoveryService(fake).RecoverUsbAsync("POS-80C", Fixtures.PosDevice.InstanceId,
            "USB001", false, TimeSpan.FromSeconds(1), cts.Token);
        Assert.False(result.Success);
        Assert.Empty(fake.RestartedDevices);
    }

    [Theory]
    [InlineData("", "USB\\VID_1234&PID_5678\\1", "USB001")]
    [InlineData("P", "NOTUSB", "USB001")]
    [InlineData("P", "USB\\VID_1234&PID_5678\\1", "LPT1")]
    public async Task InvalidInputsAreRejected(string printer, string device, string port)
        => await Assert.ThrowsAsync<ArgumentException>(() => new RecoveryService(new FakeEnvironment(Fixtures.Pos80c()))
            .RecoverUsbAsync(printer, device, port, false, TimeSpan.FromSeconds(1), CancellationToken.None));

    [Fact]
    public void ReportsContainEvidenceAndCanAnonymizeDeviceIdentifiers()
    {
        var diagnosis = new Diagnosis(Fixtures.Pos80c(), DiagnosisService.Analyze(Fixtures.Pos80c()));
        var json = ReportService.ToJson(diagnosis);
        Assert.Contains("VID_1FC9", json);
        var anonymous = ReportService.ToJson(diagnosis, true);
        Assert.DoesNotContain("9D90066D3531", anonymous);
        Assert.Contains("DISPOSITIVO-", anonymous);
        Assert.Contains("PORT_MISMATCH", ReportService.ToCsv(diagnosis));
        Assert.Contains("USB001", ReportService.ToText(diagnosis));
    }

    [Theory]
    [InlineData("Automático", 1, "Light")]
    [InlineData("Automático", 0, "Dark")]
    [InlineData("Claro", 0, "Light")]
    [InlineData("Escuro", 1, "Dark")]
    public void ThemeSelection(string mode, int windowsValue, string expected)
        => Assert.Equal(expected, ThemeSelector.Resolve(mode, windowsValue));

    [Fact]
    public void SettingsRoundTripAndRejectInvalidIntervals()
    {
        var path = Path.Combine(Path.GetTempPath(), "talos-settings-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var store = new SettingsStore(path);
            Assert.Equal("Automático", store.Load().Theme);
            store.Save(new TalosSettings { Theme = "Claro", RefreshIntervalSeconds = 30 });
            Assert.Equal(30, store.Load().RefreshIntervalSeconds);
            Assert.Throws<ArgumentOutOfRangeException>(() => store.Save(new TalosSettings { RefreshIntervalSeconds = 1 }));
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [Fact]
    public async Task PingFailureDoesNotOverrideSuccessfulTcpTest()
    {
        var result = await new NetworkDiagnostics(new FakeNetwork()).RunAsync("printer.local", 9100,
            TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.True(result.TcpConnected);
        Assert.False(result.PingResponded);
        Assert.Contains("não prova indisponibilidade", result.Detail);
    }

    [Fact]
    public async Task NetworkProbeRejectsInvalidPort()
        => await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new NetworkDiagnostics(new FakeNetwork())
            .RunAsync("printer.local", 0, TimeSpan.FromSeconds(1), CancellationToken.None));

    [Fact]
    public async Task NetworkUnavailableHasNoFalseSuccess()
    {
        var result = await new NetworkDiagnostics(new FakeNetwork { TcpConnected = false }).RunAsync("printer.local", 9100,
            TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.False(result.TcpConnected);
        Assert.Contains("não estabelecida", result.Detail);
    }

    [Fact]
    public void PortValidationProtectsUsedPortsAndInvalidNames()
    {
        Assert.True(PortValidation.IsUsed("USB002", Fixtures.Pos80c().Printers));
        Assert.Throws<ArgumentException>(() => PortValidation.ValidateTcp("USB\\001", "printer.local", 9100));
        Assert.Throws<ArgumentOutOfRangeException>(() => PortValidation.ValidateTcp("TCP-1", "printer.local", 0));
    }

    [Theory]
    [InlineData("USB001", "POS-80C", ConnectionKind.Usb)]
    [InlineData(@"\\server\printer", "Generic", ConnectionKind.Shared)]
    [InlineData("PORTPROMPT:", "Microsoft Print to PDF", ConnectionKind.Virtual)]
    [InlineData("IP_192.0.2.10", "Generic", ConnectionKind.Network)]
    public void PrinterTypeIsClassified(string port, string driver, ConnectionKind expected)
        => Assert.Equal(expected, new PrinterInfo("P", driver, port, "Normal").Connection);
}

internal sealed class FakeNetwork : INetworkTransport
{
    public bool TcpConnected { get; set; } = true;
    public Task<System.Net.IPAddress[]> ResolveAsync(string host, CancellationToken ct)
        => Task.FromResult(new[] { System.Net.IPAddress.Parse("192.0.2.10") });
    public Task<bool> ConnectAsync(string host, int port, CancellationToken ct) => Task.FromResult(TcpConnected);
    public Task<bool?> PingAsync(string host, CancellationToken ct) => Task.FromResult<bool?>(false);
}

internal static class Fixtures
{
    public static readonly DeviceInfo PosDevice = new("USB\\VID_1FC9&PID_2016\\9D90066D3531", "Suporte de impressão USB", "POS", true, "usbprint", 0);
    public static Snapshot Pos80c() => new(DateTimeOffset.Now, "LAB", "Windows 11",
        [new("POS-80C", "POS-80C", "USB002", "Error", PendingJobs: 2, PhysicalDeviceId: PosDevice.InstanceId),
         new("Epson L3250", "Epson", "USB002", "Normal"), new("Argox OS-214 Plus", "Argox", "USB003", "Normal")],
        [new("USB001", "USB Monitor", PosDevice.InstanceId, false),
         new("USB002", "USB Monitor", "USB\\VID_04B8&PID_0001\\EPSON"),
         new("USB003", "USB Monitor", "USB\\VID_0D90&PID_0002\\ARGOX")],
        [PosDevice], [new("POS-80C", "x64"), new("Epson", "x64"), new("Argox", "x64")], "Running", []);
}

internal sealed class FakeEnvironment(Snapshot initial) : IPrintEnvironment
{
    private Snapshot _snapshot = initial;
    public bool RecoverPort { get; set; } = true;
    public bool IgnorePortChange { get; set; }
    public bool AddMissingPort { get; set; }
    public bool FailRestart { get; set; }
    public bool TimeoutRestart { get; set; }
    public bool FailSpooler { get; set; }
    public List<string> PortChanges { get; } = [];
    public List<string> RestartedDevices { get; } = [];
    public Task<Snapshot> CaptureAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.FromResult(_snapshot); }
    public Task CancelJobsAsync(string printer, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.CompletedTask; }
    public Task RestartDeviceAsync(string id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (FailRestart) throw new InvalidOperationException("PnPUtil retornou código 5: acesso negado.");
        if (TimeoutRestart) throw new TimeoutException("PnPUtil excedeu o prazo.");
        RestartedDevices.Add(id); return Task.CompletedTask;
    }
    public Task ScanHardwareAsync(string id, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.CompletedTask; }
    public Task RestartSpoolerAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (FailSpooler) throw new InvalidOperationException("Spooler não iniciou.");
        if (RecoverPort) _snapshot = _snapshot with { Ports = AddMissingPort
            ? _snapshot.Ports.Append(new PortInfo("USB001", "USB Monitor", Fixtures.PosDevice.InstanceId)).ToArray()
            : _snapshot.Ports.Select(p => p.Name == "USB001" ? p with { IsAvailable = true } : p).ToArray() };
        return Task.CompletedTask;
    }
    public Task SetPrinterPortAsync(string printer, string port, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); PortChanges.Add($"{printer}:{port}");
        if (!IgnorePortChange) _snapshot = _snapshot with { Printers = _snapshot.Printers.Select(p => p.Name == printer ? p with { Port = port } : p).ToArray() };
        return Task.CompletedTask;
    }
}
