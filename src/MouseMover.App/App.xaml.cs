using System.Windows;
using System.Windows.Threading;
using MouseMover.App.Services;
using MouseMover.App.ViewModels;
using MouseMover.Core.Lifecycle;
using MouseMover.Core.Settings;
using MouseMover.Core.Tutorial;
using MouseMover.Platform.Windows.Input;
using MouseMover.Platform.Windows.Logging;
using MouseMover.Platform.Windows.Power;
using MouseMover.Platform.Windows.Session;
using MouseMover.Platform.Windows.Startup;
using MouseMover.Platform.Windows.Storage;
using MouseMover.Platform.Windows.Timing;
using MouseMover.Platform.Windows.Updates;

namespace MouseMover.App;

public partial class App : System.Windows.Application
{
    private SingleInstanceCoordinator? _singleInstance;
    private ThemeService? _themeService;
    private RollingFileLogger? _logger;
    private WindowsPowerAssertion? _powerAssertion;
    private WindowsSessionStateMonitor? _sessionMonitor;
    private GitHubUpdateService? _updateService;
    private MouseMoverStateMachine? _stateMachine;
    private MainViewModel? _viewModel;
    private TrayIconService? _trayIcon;
    private MainWindow? _mainWindow;
    private bool _isQuitting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstanceCoordinator();
        if (!_singleInstance.IsPrimaryInstance)
        {
            _singleInstance.SignalPrimaryInstance();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _logger = new RollingFileLogger(WindowsAppDataPaths.LogFilePath);
        _logger.LogInfo("AppStarted:1.0.0");

        _themeService = new ThemeService(Resources);

        AtomicFileSettingsStore settingsStore = new(WindowsAppDataPaths.SettingsFilePath);
        SettingsLoadResult initialLoad = settingsStore.Load();

        string executablePath = Environment.ProcessPath ?? AppContext.BaseDirectory;
        WindowsStartupManager startupManager = new(executablePath);

        WindowsInputSimulator inputSimulator = new();
        WindowsIdleTimeProvider idleTime = new();
        _powerAssertion = new WindowsPowerAssertion();
        _sessionMonitor = new WindowsSessionStateMonitor();
        SystemClock clock = new();
        SystemRandomProvider random = new();

        _stateMachine = new MouseMoverStateMachine(
            inputSimulator,
            idleTime,
            _powerAssertion,
            clock,
            random,
            _sessionMonitor,
            initialLoad.Settings);

        Version appVersion = typeof(App).Assembly.GetName().Version ?? new Version(1, 0, 0);
        _updateService = new GitHubUpdateService(appVersion);

        TutorialController tutorial = new();
        _viewModel = new MainViewModel(
            _stateMachine,
            tutorial,
            settingsStore,
            startupManager,
            _updateService,
            appVersion,
            QuitApplication,
            _logger,
            action => Dispatcher.BeginInvoke(action),
            initialLoad);

        _trayIcon = new TrayIconService();
        _trayIcon.ToggleRequested += (_, _) => Dispatcher.BeginInvoke(() => _viewModel.TrayToggleCommand.Execute(null));
        _trayIcon.OpenRequested += (_, _) => Dispatcher.BeginInvoke(RestoreMainWindow);
        _trayIcon.TutorialRequested += (_, _) => Dispatcher.BeginInvoke(OpenAndStartTutorial);
        _trayIcon.CheckForUpdatesRequested += (_, _) => Dispatcher.BeginInvoke(OpenAndCheckForUpdates);
        _trayIcon.QuitRequested += (_, _) => Dispatcher.BeginInvoke(QuitApplication);

        _viewModel.LifecycleStateUpdated += (_, state) => _trayIcon?.UpdateState(state);

        _singleInstance.ActivationRequested += (_, _) => Dispatcher.BeginInvoke(RestoreMainWindow);

        _mainWindow = new MainWindow(_viewModel, _trayIcon, () => _isQuitting);
        MainWindow = _mainWindow;
        _mainWindow.Show();

        // Silent non-blocking check on startup: asks the user only when a newer version is available.
        _ = _viewModel.CheckForUpdatesOnStartupAsync();
    }

    private void RestoreMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        _mainWindow.RestoreFromTrayOrActivation();
    }

    private void OpenAndStartTutorial()
    {
        RestoreMainWindow();
        _viewModel?.StartTutorial();
    }

    private void OpenAndCheckForUpdates()
    {
        RestoreMainWindow();
        _viewModel?.CheckForUpdatesCommand.Execute(null);
    }

    private void QuitApplication()
    {
        if (_isQuitting)
        {
            return;
        }

        _isQuitting = true;
        _logger?.LogInfo("AppQuitting");
        _mainWindow?.Close();
        Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogWarning("UnhandledUiError");
        System.Windows.MessageBox.Show(
            "Something unexpected happened. Mouse Mover will try to keep working safely—or you can close and reopen it anytime.",
            "Mouse Mover",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        _trayIcon?.Dispose();
        _viewModel?.Dispose();
        _stateMachine?.Dispose();
        _powerAssertion?.Dispose();
        _sessionMonitor?.Dispose();
        _updateService?.Dispose();
        _themeService?.Dispose();
        _singleInstance?.Dispose();
        _logger?.LogInfo("AppExited");
        base.OnExit(e);
    }
}
