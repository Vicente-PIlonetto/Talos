namespace Talos.Core;

public enum Severity { Normal, Attention, Error, Unverified }
public enum ConnectionKind { Usb, Network, Shared, Virtual, Local, Unknown }

public sealed record PrinterInfo(string Name, string Driver, string Port, string Status, bool IsDefault = false,
    bool IsShared = false, int PendingJobs = 0, string? ShareName = null, string? PhysicalDeviceId = null,
    ConnectionKind? ConnectionOverride = null)
{
    public ConnectionKind Connection => ConnectionOverride ?? PrinterClassifier.Classify(this);
    public string ConnectionLabel => Connection switch { ConnectionKind.Usb => "USB", ConnectionKind.Network => "Rede",
        ConnectionKind.Shared => "Compartilhada", ConnectionKind.Virtual => "Virtual", ConnectionKind.Local => "Local", _ => "Não identificada" };
}
public sealed record PortInfo(string Name, string Monitor, string? PhysicalDeviceId = null, bool IsAvailable = true,
    string? Description = null, string? Address = null, int? TcpPort = null);
public sealed record DeviceInfo(string InstanceId, string Name, string? Manufacturer, bool IsPresent,
    string? Service, int ProblemCode, string? ParentId = null, string? Location = null,
    string? ClassName = null, string? Driver = null, IReadOnlyList<string>? HardwareIds = null,
    IReadOnlyList<string>? Children = null)
{
    public string VidPid
    {
        get { var (vid, pid) = UsbIdentity.Parse(InstanceId); return vid is null ? "" : $"{vid}:{pid}"; }
    }
}
public sealed record DriverInfo(string Name, string Environment, string? Manufacturer = null, string? Version = null);
public sealed record JobInfo(string Printer, int Id, string Document, string User, DateTime Submitted,
    int Pages, string Status);
public sealed record EventInfo(DateTimeOffset Time, string Log, string Provider, int Id, int Level);
public sealed record ServiceInfo(string Name, string Status, string StartMode);
public sealed record Finding(Severity Severity, string Code, string Description, string Evidence,
    string? Device, string? Cause, string Confidence, string? Action);
public sealed record Snapshot(DateTimeOffset CapturedAt, string Computer, string WindowsVersion,
    IReadOnlyList<PrinterInfo> Printers, IReadOnlyList<PortInfo> Ports,
    IReadOnlyList<DeviceInfo> Devices, IReadOnlyList<DriverInfo> Drivers,
    string SpoolerStatus, IReadOnlyList<string> UnavailableSources)
{
    public string Architecture { get; init; } = "";
    public bool? IsAdministrator { get; init; }
    public IReadOnlyList<EventInfo> Events { get; init; } = [];
    public IReadOnlyList<ServiceInfo> Services { get; init; } = [];
    public IReadOnlyList<string> SetupApiEvidence { get; init; } = [];
}
public sealed record Diagnosis(Snapshot Snapshot, IReadOnlyList<Finding> Findings);
public sealed record RecoveryStep(string Name, bool Success, string Detail);
public sealed record RecoveryResult(bool Success, IReadOnlyList<RecoveryStep> Steps,
    string? PreviousPort, string? FinalPort);

public interface IPrintEnvironment
{
    Task<Snapshot> CaptureAsync(CancellationToken cancellationToken);
    Task CancelJobsAsync(string printer, CancellationToken cancellationToken);
    Task RestartDeviceAsync(string instanceId, CancellationToken cancellationToken);
    Task ScanHardwareAsync(string instanceId, CancellationToken cancellationToken);
    Task RestartSpoolerAsync(CancellationToken cancellationToken);
    Task SetPrinterPortAsync(string printer, string port, CancellationToken cancellationToken);
}
