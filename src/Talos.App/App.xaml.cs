using System.Windows;
using Microsoft.Win32;
using System.Windows.Threading;
using Talos.App.ViewModels;
using Talos.Windows;

namespace Talos.App;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private DispatcherTimer? _themeTimer;
    private DispatcherTimer? _refreshTimer;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _viewModel = new MainViewModel(new WindowsEnvironment());
        ThemeManager.Apply(_viewModel.Theme);
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        _themeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _themeTimer.Tick += (_, _) => { if (_viewModel?.Theme == "Automático") ThemeManager.Apply("Automático"); };
        _themeTimer.Start();
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_viewModel.RefreshIntervalSeconds) };
        _refreshTimer.Tick += (_, _) => { if (_viewModel is { IsBusy: false }) _ = _viewModel.RefreshAsync(); };
        _viewModel.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(MainViewModel.RefreshIntervalSeconds) && _refreshTimer is not null) _refreshTimer.Interval = TimeSpan.FromSeconds(_viewModel.RefreshIntervalSeconds); };
        _refreshTimer.Start();
        new MainWindow { DataContext = _viewModel }.Show();
        _ = _viewModel.RefreshAsync();
    }
    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_viewModel?.Theme == "Automático") Dispatcher.Invoke(() => ThemeManager.Apply("Automático"));
    }
    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        _themeTimer?.Stop();
        _refreshTimer?.Stop();
        base.OnExit(e);
    }
}
