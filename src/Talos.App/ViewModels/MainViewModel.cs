using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Input;
using Talos.Core;
using Talos.Windows;

namespace Talos.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly WindowsEnvironment _environment;
    private readonly DiagnosisService _diagnosis;
    private readonly RecoveryService _recovery;
    private readonly SettingsStore _settingsStore;
    private TalosSettings _settings = new();
    private readonly string _historyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Talos", "history");
    private CancellationTokenSource? _operation;
    private Snapshot? _snapshot;
    private Diagnosis? _lastDiagnosis;
    private bool _isBusy;
    private string _status = "Aguardando inventário";
    private string _theme = "Automático";
    private int _refreshInterval = 60;
    private int _operationTimeout = 60;
    private int _historyRetention = 90;
    private int _selectedTab;
    private PrinterInfo? _selectedPrinter;
    private DeviceInfo? _selectedDevice;
    private PortInfo? _selectedPort;
    private JobInfo? _selectedJob;
    private string _expectedPort = "";
    private bool _cancelPendingJobs;
    private string _spooler = "Desconhecido";
    private string _summary = "Consultando ambiente...";
    private string _reportFormat = "JSON";
    private bool _anonymizeReport;
    private HistoryEntry? _selectedHistory;
    private string _historyDetail = "";
    private string _historyFilter = "";
    private DateTime? _historyFrom;
    private string _networkHost = "";
    private int _networkPort = 9100;
    private string _networkResult = "";
    private string _newPortName = "";
    private string _newPortHost = "";
    private int _newPortNumber = 9100;
    public event PropertyChangedEventHandler? PropertyChanged;
    public ObservableCollection<PrinterInfo> Printers { get; } = [];
    public ObservableCollection<PortInfo> Ports { get; } = [];
    public ObservableCollection<DeviceInfo> Devices { get; } = [];
    public ObservableCollection<DriverInfo> Drivers { get; } = [];
    public ObservableCollection<JobInfo> Jobs { get; } = [];
    public ObservableCollection<Finding> Findings { get; } = [];
    public ObservableCollection<RecoveryStep> RecoverySteps { get; } = [];
    public ObservableCollection<EventInfo> Events { get; } = [];
    public ObservableCollection<string> SetupApiEvidence { get; } = [];
    public ObservableCollection<HistoryEntry> History { get; } = [];
    public ObservableCollection<HistoryEntry> VisibleHistory { get; } = [];
    public IReadOnlyList<string> Themes { get; } = ["Automático", "Claro", "Escuro"];
    public IReadOnlyList<int> RefreshIntervals { get; } = [15, 30, 60, 120, 300];
    public IReadOnlyList<int> OperationTimeouts { get; } = [10, 30, 60, 120, 300];
    public IReadOnlyList<int> RetentionOptions { get; } = [30, 90, 180, 365];
    public IReadOnlyList<string> ReportFormats { get; } = ["JSON", "TXT", "CSV"];
    public IReadOnlyList<int> NetworkPorts { get; } = [9100, 631, 515, 445];
    public ICommand RefreshCommand { get; }
    public ICommand DiagnoseCommand { get; }
    public ICommand RecoverCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand NavigateCommand { get; }
    public ICommand LoadJobsCommand { get; }
    public ICommand CancelJobCommand { get; }
    public ICommand TestPageCommand { get; }
    public ICommand RestartSpoolerCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand OpenHistoryCommand { get; }
    public ICommand DeleteHistoryCommand { get; }
    public ICommand NetworkTestCommand { get; }
    public ICommand AddPrinterCommand { get; }
    public ICommand RemovePrinterCommand { get; }
    public ICommand DefaultPrinterCommand { get; }
    public ICommand PrinterPropertiesCommand { get; }
    public ICommand PrinterPreferencesCommand { get; }
    public ICommand WindowsQueueCommand { get; }
    public ICommand ScanSelectedDeviceCommand { get; }
    public ICommand RestartSelectedDeviceCommand { get; }
    public ICommand AddTcpPortCommand { get; }
    public ICommand RemovePortCommand { get; }
    public ICommand AssignPortCommand { get; }
    public ICommand EnableOperationalLogCommand { get; }

    public MainViewModel(WindowsEnvironment environment)
    {
        _environment = environment;
        _diagnosis = new DiagnosisService(environment);
        _recovery = new RecoveryService(environment);
        var portablePath = Path.Combine(AppContext.BaseDirectory, "settings.json");
        var localPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Talos", "settings.json");
        _settingsStore = new SettingsStore(File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag")) ? portablePath : localPath);
        try { _settings = _settingsStore.Load(); } catch { _settings = new TalosSettings(); }
        _theme = _settings.Theme;
        _refreshInterval = _settings.RefreshIntervalSeconds;
        _operationTimeout = _settings.OperationTimeoutSeconds;
        _historyRetention = _settings.HistoryRetentionDays;
        _environment.Timeout = TimeSpan.FromSeconds(_operationTimeout);
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
        DiagnoseCommand = new RelayCommand(_ => _ = DiagnoseAsync());
        RecoverCommand = new RelayCommand(_ => _ = RecoverAsync());
        CancelCommand = new RelayCommand(_ => _operation?.Cancel());
        NavigateCommand = new RelayCommand(index => { if (int.TryParse(index?.ToString(), out var value)) SelectedTab = value; });
        LoadJobsCommand = new RelayCommand(_ => _ = LoadJobsAsync());
        CancelJobCommand = new RelayCommand(_ => _ = CancelJobAsync());
        TestPageCommand = new RelayCommand(_ => _ = TestPageAsync());
        RestartSpoolerCommand = new RelayCommand(_ => _ = RestartSpoolerAsync());
        ExportCommand = new RelayCommand(_ => _ = ExportAsync());
        OpenHistoryCommand = new RelayCommand(_ => OpenHistory());
        DeleteHistoryCommand = new RelayCommand(_ => DeleteHistory());
        NetworkTestCommand = new RelayCommand(_ => _ = NetworkTestAsync());
        AddPrinterCommand = new RelayCommand(_ => OpenDialog("add"));
        RemovePrinterCommand = new RelayCommand(_ => _ = RemovePrinterAsync());
        DefaultPrinterCommand = new RelayCommand(_ => _ = DefaultPrinterAsync());
        PrinterPropertiesCommand = new RelayCommand(_ => OpenDialog("properties"));
        PrinterPreferencesCommand = new RelayCommand(_ => OpenDialog("preferences"));
        WindowsQueueCommand = new RelayCommand(_ => OpenDialog("queue"));
        ScanSelectedDeviceCommand = new RelayCommand(_ => _ = ScanSelectedDeviceAsync());
        RestartSelectedDeviceCommand = new RelayCommand(_ => _ = RestartSelectedDeviceAsync());
        AddTcpPortCommand = new RelayCommand(_ => _ = AddTcpPortAsync());
        RemovePortCommand = new RelayCommand(_ => _ = RemovePortAsync());
        AssignPortCommand = new RelayCommand(_ => _ = AssignPortAsync());
        EnableOperationalLogCommand = new RelayCommand(_ => _ = EnableOperationalLogAsync());
        LoadHistory();
    }
    public bool IsBusy { get => _isBusy; private set => Set(ref _isBusy, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public string Spooler { get => _spooler; private set => Set(ref _spooler, value); }
    public int SelectedTab { get => _selectedTab; set => Set(ref _selectedTab, value); }
    public PrinterInfo? SelectedPrinter { get => _selectedPrinter; set { Set(ref _selectedPrinter, value); ExpectedPort = value?.Port ?? ""; } }
    public DeviceInfo? SelectedDevice { get => _selectedDevice; set => Set(ref _selectedDevice, value); }
    public PortInfo? SelectedPort { get => _selectedPort; set => Set(ref _selectedPort, value); }
    public JobInfo? SelectedJob { get => _selectedJob; set => Set(ref _selectedJob, value); }
    public string ExpectedPort { get => _expectedPort; set => Set(ref _expectedPort, value); }
    public bool CancelPendingJobs { get => _cancelPendingJobs; set => Set(ref _cancelPendingJobs, value); }
    public string ReportFormat { get => _reportFormat; set => Set(ref _reportFormat, value); }
    public bool AnonymizeReport { get => _anonymizeReport; set => Set(ref _anonymizeReport, value); }
    public HistoryEntry? SelectedHistory { get => _selectedHistory; set => Set(ref _selectedHistory, value); }
    public string HistoryDetail { get => _historyDetail; private set => Set(ref _historyDetail, value); }
    public string HistoryFilter { get => _historyFilter; set { if (Set(ref _historyFilter, value)) ApplyHistoryFilter(); } }
    public DateTime? HistoryFrom { get => _historyFrom; set { if (Set(ref _historyFrom, value)) ApplyHistoryFilter(); } }
    public string NetworkHost { get => _networkHost; set => Set(ref _networkHost, value); }
    public int NetworkPort { get => _networkPort; set => Set(ref _networkPort, value); }
    public string NetworkResultText { get => _networkResult; private set => Set(ref _networkResult, value); }
    public string NewPortName { get => _newPortName; set => Set(ref _newPortName, value); }
    public string NewPortHost { get => _newPortHost; set => Set(ref _newPortHost, value); }
    public int NewPortNumber { get => _newPortNumber; set => Set(ref _newPortNumber, value); }
    public string Theme
    {
        get => _theme;
        set
        {
            if (Set(ref _theme, value))
            {
                ThemeManager.Apply(value);
                SaveSettings();
            }
        }
    }
    public int RefreshIntervalSeconds { get => _refreshInterval; set { if (Set(ref _refreshInterval, value)) SaveSettings(); } }
    public int OperationTimeoutSeconds { get => _operationTimeout; set { if (Set(ref _operationTimeout, value)) { _environment.Timeout = TimeSpan.FromSeconds(value); SaveSettings(); } } }
    public int HistoryRetentionDays { get => _historyRetention; set { if (Set(ref _historyRetention, value)) { SaveSettings(); LoadHistory(); } } }
    private void SaveSettings()
    {
        try
        {
            _settings = _settings with { Theme = _theme, RefreshIntervalSeconds = _refreshInterval,
                OperationTimeoutSeconds = _operationTimeout, HistoryRetentionDays = _historyRetention };
            _settingsStore.Save(_settings);
        }
        catch (Exception ex) { Status = "Não foi possível salvar configurações: " + ex.Message; }
    }
    public async Task RefreshAsync() => await ExecuteAsync(async ct =>
    {
        var snapshot = await _environment.CaptureAsync(ct);
        ApplySnapshot(snapshot);
        Status = snapshot.UnavailableSources.Count == 0 ? "Inventário atualizado" : "Inventário parcial: " + string.Join("; ", snapshot.UnavailableSources);
    });
    private void ApplySnapshot(Snapshot snapshot)
    {
        var selectedName = _selectedPrinter?.Name;
        var selectedDeviceId = _selectedDevice?.InstanceId;
        var selectedPortName = _selectedPort?.Name;
        var expectedPort = _expectedPort;
        _snapshot = snapshot;
        Replace(Printers, snapshot.Printers);
        Replace(Ports, snapshot.Ports);
        Replace(Devices, snapshot.Devices);
        Replace(Drivers, snapshot.Drivers);
        Replace(Events, snapshot.Events);
        Replace(SetupApiEvidence, snapshot.SetupApiEvidence);
        if (selectedName is not null) SelectedPrinter = Printers.FirstOrDefault(p => p.Name.Equals(selectedName, StringComparison.OrdinalIgnoreCase));
        if (selectedDeviceId is not null) SelectedDevice = Devices.FirstOrDefault(d => d.InstanceId.Equals(selectedDeviceId, StringComparison.OrdinalIgnoreCase));
        if (selectedPortName is not null) SelectedPort = Ports.FirstOrDefault(p => p.Name.Equals(selectedPortName, StringComparison.OrdinalIgnoreCase));
        if (selectedName is not null && SelectedPrinter is not null) ExpectedPort = expectedPort;
        Spooler = snapshot.SpoolerStatus;
        Summary = $"{Printers.Count} impressora(s)  ·  {Printers.Sum(p => p.PendingJobs)} trabalho(s) pendente(s)  ·  Spooler: {Spooler}";
    }
    private async Task DiagnoseAsync() => await ExecuteAsync(async ct =>
    {
        var diagnosis = await _diagnosis.RunAsync(ct);
        _lastDiagnosis = diagnosis;
        await SaveHistoryAsync("Diagnóstico", null, ReportService.ToJson(diagnosis), ct);
        ApplySnapshot(diagnosis.Snapshot);
        Replace(Findings, diagnosis.Findings);
        Status = $"Diagnóstico concluído: {Findings.Count} resultado(s).";
        SelectedTab = 2;
    });
    private async Task RecoverAsync()
    {
        if (SelectedPrinter is null || SelectedDevice is null)
        { Status = "Selecione a impressora e o dispositivo USB na tela de reparo."; return; }
        var printer = SelectedPrinter;
        var device = SelectedDevice;
        var expected = ExpectedPort.Trim();
        var jobsText = CancelPendingJobs ? $" Serão cancelados definitivamente {printer.PendingJobs} trabalho(s) somente de {printer.Name}." : "";
        if (!Confirm($"Reiniciar o dispositivo {device.Name} e o Spooler? Todas as filas podem ser interrompidas temporariamente. A porta {expected} só será aplicada se a identidade for confirmada.{jobsText}")) return;
        await ExecuteAsync(async ct =>
        {
            var result = await _recovery.RecoverUsbAsync(printer.Name, device.InstanceId, expected, CancelPendingJobs, TimeSpan.FromSeconds(_operationTimeout), ct);
            Replace(RecoverySteps, result.Steps);
            await SaveHistoryAsync("Reparo USB", printer.Name, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }), ct);
            Status = result.Success ? "Associação validada. Confirme a impressão física com uma página de teste." : "Reparo interrompido: " + result.Steps.LastOrDefault()?.Detail;
            if (result.Success) ApplySnapshot(await _environment.CaptureAsync(ct));
            SelectedTab = 8;
        });
    }
    private async Task LoadJobsAsync()
    {
        if (SelectedPrinter is null) { Status = "Selecione uma impressora."; return; }
        await ExecuteAsync(async ct => { Replace(Jobs, await _environment.JobsAsync(SelectedPrinter.Name, ct)); SelectedTab = 6; Status = $"{Jobs.Count} trabalho(s) na fila."; });
    }
    private async Task CancelJobAsync()
    {
        if (SelectedJob is null) return;
        if (!Confirm($"Cancelar definitivamente o trabalho {SelectedJob.Id} da impressora {SelectedJob.Printer}?")) return;
        var job = SelectedJob;
        await ExecuteAsync(async ct => { await _environment.CancelJobAsync(job.Printer, job.Id, ct); Replace(Jobs, await _environment.JobsAsync(job.Printer, ct)); Status = "Trabalho cancelado."; });
    }
    private async Task TestPageAsync()
    {
        if (SelectedPrinter is null) { Status = "Selecione uma impressora."; return; }
        var name = SelectedPrinter.Name;
        await ExecuteAsync(async ct => { await _environment.PrintWindowsTestPageAsync(name, ct); Status = "Página de teste solicitada ao Windows. Confirme a saída física."; });
    }
    private async Task RestartSpoolerAsync()
    {
        var count = Printers.Sum(p => p.PendingJobs);
        if (!Confirm($"Reiniciar o Spooler? {count} trabalho(s) ativo(s) podem ser interrompidos temporariamente.")) return;
        await ExecuteAsync(async ct => { await _environment.RestartSpoolerAsync(ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = "Spooler reiniciado e validado."; });
    }
    private async Task ExportAsync()
    {
        if (_lastDiagnosis is null) { Status = "Execute o diagnóstico antes de exportar."; return; }
        await ExecuteAsync(async ct =>
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Talos", "Relatorios");
            Directory.CreateDirectory(folder);
            var extension = ReportFormat.ToLowerInvariant();
            var file = Path.Combine(folder, $"diagnostico-{DateTime.Now:yyyyMMdd-HHmmss}.{extension}");
            var content = ReportFormat switch { "TXT" => ReportService.ToText(_lastDiagnosis, AnonymizeReport),
                "CSV" => ReportService.ToCsv(_lastDiagnosis, AnonymizeReport), _ => ReportService.ToJson(_lastDiagnosis, AnonymizeReport) };
            await File.WriteAllTextAsync(file, content, ct);
            Status = "Relatório salvo em " + file;
        });
    }
    private async Task NetworkTestAsync()
    {
        await ExecuteAsync(async ct =>
        {
            var result = await new NetworkDiagnostics(new NativeNetworkTransport()).RunAsync(NetworkHost.Trim(), NetworkPort,
                TimeSpan.FromSeconds(_operationTimeout), ct);
            NetworkResultText = $"Host: {result.Host}\nEndereços: {string.Join(", ", result.Addresses)}\nTCP {result.Port}: {(result.TcpConnected ? "conectado" : "sem conexão")}\nPing: {result.PingResponded?.ToString() ?? "não verificado"}\n{result.Detail}";
            Status = result.Detail;
        });
    }
    private void OpenDialog(string action)
    {
        try
        {
            if (action != "add" && SelectedPrinter is null) { Status = "Selecione uma impressora."; return; }
            WindowsEnvironment.OpenPrinterDialog(action, SelectedPrinter?.Name);
            Status = "Diálogo do Windows aberto.";
        }
        catch (Exception ex) { Status = "Falha ao abrir diálogo: " + ex.Message; }
    }
    private async Task DefaultPrinterAsync()
    {
        if (SelectedPrinter is null) { Status = "Selecione uma impressora."; return; }
        var name = SelectedPrinter.Name;
        await ExecuteAsync(async ct => { await _environment.SetDefaultPrinterAsync(name, ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = $"{name} definida como padrão."; });
    }
    private async Task RemovePrinterAsync()
    {
        if (SelectedPrinter is null) { Status = "Selecione uma impressora."; return; }
        var printer = SelectedPrinter;
        if (!Confirm($"Remover a fila {printer.Name}? {printer.PendingJobs} trabalho(s) pendente(s) podem ser perdidos.")) return;
        await ExecuteAsync(async ct => { await _environment.RemovePrinterAsync(printer.Name, ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = $"Fila {printer.Name} removida."; });
    }
    private async Task ScanSelectedDeviceAsync()
    {
        if (SelectedDevice is null) { Status = "Selecione um dispositivo USB."; return; }
        var id = SelectedDevice.InstanceId;
        await ExecuteAsync(async ct => { await _environment.ScanHardwareAsync(id, ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = "Subárvore do dispositivo reenumerada."; });
    }
    private async Task RestartSelectedDeviceAsync()
    {
        if (SelectedDevice is null || !string.Equals(SelectedDevice.Service, "usbprint", StringComparison.OrdinalIgnoreCase))
        { Status = "Reinício direto disponível apenas para dispositivo usbprint."; return; }
        var device = SelectedDevice;
        if (!Confirm($"Reiniciar somente {device.Name} ({device.InstanceId})?")) return;
        await ExecuteAsync(async ct => { await _environment.RestartDeviceAsync(device.InstanceId, ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = "Dispositivo reiniciado."; });
    }
    private async Task AddTcpPortAsync()
    {
        try { PortValidation.ValidateTcp(NewPortName.Trim(), NewPortHost.Trim(), NewPortNumber); }
        catch (Exception ex) { Status = ex.Message; return; }
        await ExecuteAsync(async ct => { await _environment.AddTcpPortAsync(NewPortName.Trim(), NewPortHost.Trim(), NewPortNumber, ct);
            ApplySnapshot(await _environment.CaptureAsync(ct)); Status = "Porta TCP/IP criada."; });
    }
    private async Task RemovePortAsync()
    {
        if (SelectedPort is null) { Status = "Selecione uma porta."; return; }
        var port = SelectedPort.Name;
        if (PortValidation.IsUsed(port, Printers)) { Status = "Porta utilizada por uma impressora; altere a associação antes de removê-la."; return; }
        if (!Confirm($"Remover a porta não utilizada {port}?")) return;
        await ExecuteAsync(async ct => { await _environment.RemovePortAsync(port, ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = "Porta removida."; });
    }
    private async Task AssignPortAsync()
    {
        if (SelectedPrinter is null || SelectedPort is null) { Status = "Selecione uma impressora e uma porta."; return; }
        var printer = SelectedPrinter;
        var port = SelectedPort;
        if (!port.IsAvailable) { Status = "Porta não enumerada no Spooler; use o reparo USB."; return; }
        var evidence = port.PhysicalDeviceId is null ? "Identidade física não confirmada." : $"Dispositivo físico: {port.PhysicalDeviceId}.";
        if (!Confirm($"Associar {printer.Name} à porta {port.Name}? {evidence}")) return;
        await ExecuteAsync(async ct =>
        {
            await _environment.SetPrinterPortAsync(printer.Name, port.Name, ct);
            var snapshot = await _environment.CaptureAsync(ct);
            ApplySnapshot(snapshot);
            Status = snapshot.Printers.Any(p => p.Name.Equals(printer.Name, StringComparison.OrdinalIgnoreCase) && p.Port.Equals(port.Name, StringComparison.OrdinalIgnoreCase))
                ? "Associação confirmada no Spooler; teste a impressão física." : "Alteração enviada, mas a associação não foi confirmada.";
        });
    }
    private async Task EnableOperationalLogAsync()
    {
        if (!Confirm("Habilitar o log Microsoft-Windows-PrintService/Operational? O Windows passará a registrar eventos de impressão.")) return;
        await ExecuteAsync(async ct => { await _environment.EnableOperationalLogAsync(ct); ApplySnapshot(await _environment.CaptureAsync(ct)); Status = "Log operacional habilitado."; });
    }
    private async Task SaveHistoryAsync(string kind, string? printer, string json, CancellationToken ct)
    {
        Directory.CreateDirectory(_historyPath);
        var file = Path.Combine(_historyPath, $"{DateTime.Now:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.json");
        using var document = JsonDocument.Parse(json);
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new { Date = DateTimeOffset.Now, Kind = kind, Printer = printer, Detail = document.RootElement }, new JsonSerializerOptions { WriteIndented = true }), ct);
        LoadHistory();
    }
    private void LoadHistory()
    {
        History.Clear();
        if (!Directory.Exists(_historyPath)) return;
        var cutoff = DateTime.UtcNow.AddDays(-_historyRetention);
        foreach (var file in Directory.EnumerateFiles(_historyPath, "*.json").OrderByDescending(f => f).Take(200))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff) { File.Delete(file); continue; }
                using var json = JsonDocument.Parse(File.ReadAllText(file));
                var date = json.RootElement.GetProperty("Date").GetDateTimeOffset();
                if (date < DateTimeOffset.Now.AddDays(-_historyRetention)) continue;
                History.Add(new(file, date, json.RootElement.GetProperty("Kind").GetString() ?? "",
                    json.RootElement.GetProperty("Printer").GetString()));
            }
            catch (Exception ex) { Status = "Registro de histórico inválido: " + ex.Message; }
        }
        ApplyHistoryFilter();
    }
    private void ApplyHistoryFilter()
    {
        VisibleHistory.Clear();
        foreach (var entry in History.Where(x =>
            (string.IsNullOrWhiteSpace(_historyFilter) || x.Kind.Contains(_historyFilter, StringComparison.OrdinalIgnoreCase) ||
             (x.Printer?.Contains(_historyFilter, StringComparison.OrdinalIgnoreCase) == true)) &&
            (_historyFrom is null || x.Date.LocalDateTime.Date >= _historyFrom.Value.Date))) VisibleHistory.Add(entry);
    }
    private void OpenHistory()
    {
        if (SelectedHistory is null) return;
        try { HistoryDetail = File.ReadAllText(SelectedHistory.File); }
        catch (Exception ex) { Status = "Falha ao abrir histórico: " + ex.Message; }
    }
    private void DeleteHistory()
    {
        if (SelectedHistory is null || !Confirm("Excluir este registro do histórico local?")) return;
        try { File.Delete(SelectedHistory.File); HistoryDetail = ""; LoadHistory(); Status = "Registro excluído."; }
        catch (Exception ex) { Status = "Falha ao excluir: " + ex.Message; }
    }
    private async Task ExecuteAsync(Func<CancellationToken, Task> action)
    {
        if (IsBusy) { Status = "Aguarde a operação atual."; return; }
        IsBusy = true;
        _operation = new CancellationTokenSource();
        try { await action(_operation.Token); }
        catch (OperationCanceledException) { Status = "Operação cancelada."; }
        catch (Exception ex) { Status = "Falha: " + ex.Message; }
        finally { _operation.Dispose(); _operation = null; IsBusy = false; }
    }
    private static bool Confirm(string message) => System.Windows.MessageBox.Show(message, "Talos", System.Windows.MessageBoxButton.YesNo,
        System.Windows.MessageBoxImage.Warning) == System.Windows.MessageBoxResult.Yes;
    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values) { target.Clear(); foreach (var item in values) target.Add(item); }
    private bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    { if (Equals(field, value)) return false; field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property)); return true; }
}

public sealed record HistoryEntry(string File, DateTimeOffset Date, string Kind, string? Printer);

public sealed class RelayCommand(Action<object?> execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute(parameter);
}
