using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MouseMover.Core.Abstractions;
using MouseMover.Core.Lifecycle;
using MouseMover.Core.Settings;
using MouseMover.Core.Tutorial;
using MouseMover.Core.Updates;
using MouseMover.Platform.Windows.Logging;

namespace MouseMover.App.ViewModels;

/// <summary>
/// MVVM presentation layer connecting MouseMover.Core state/tutorial/settings to WPF UI,
/// taskbar indicators, and the system tray without placing domain logic in views.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly MouseMoverStateMachine _stateMachine;
    private readonly TutorialController _tutorial;
    private readonly ISettingsStore _settingsStore;
    private readonly IStartupManager _startupManager;
    private readonly IUpdateService _updateService;
    private readonly Version _currentVersion;
    private readonly Action _requestQuitForUpdate;
    private readonly RollingFileLogger _logger;
    private readonly Action<Action> _dispatchToUi;

    private UserSettings _settings;
    private string? _noticeMessage;
    private UpdateReleaseInfo? _availableUpdate;
    private string? _updatePromptMessage;
    private bool _isCheckingForUpdates;
    private bool _isDownloadingUpdate;
    private bool _disposed;

    public MainViewModel(
        MouseMoverStateMachine stateMachine,
        TutorialController tutorial,
        ISettingsStore settingsStore,
        IStartupManager startupManager,
        IUpdateService updateService,
        Version currentVersion,
        Action requestQuitForUpdate,
        RollingFileLogger logger,
        Action<Action> dispatchToUi,
        SettingsLoadResult initialLoad)
    {
        _stateMachine = stateMachine ?? throw new ArgumentNullException(nameof(stateMachine));
        _tutorial = tutorial ?? throw new ArgumentNullException(nameof(tutorial));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        _updateService = updateService ?? throw new ArgumentNullException(nameof(updateService));
        _currentVersion = UpdateReleaseParser.NormalizeVersion(currentVersion ?? throw new ArgumentNullException(nameof(currentVersion)));
        _requestQuitForUpdate = requestQuitForUpdate ?? throw new ArgumentNullException(nameof(requestQuitForUpdate));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dispatchToUi = dispatchToUi ?? throw new ArgumentNullException(nameof(dispatchToUi));

        bool actualStartup = _startupManager.IsEnabled();
        _settings = initialLoad.Settings with { StartWithWindows = actualStartup };
        _stateMachine.UpdateSettings(_settings);
        _noticeMessage = initialLoad.NoticeMessage;

        IntervalOptions =
        [
            new(IntervalPreset.Every1Minute, "Every 1 minute"),
            new(IntervalPreset.Every3Minutes, "Every 3 minutes (Recommended)"),
            new(IntervalPreset.Every4Minutes, "Every 4 minutes"),
        ];

        AutoStopOptions =
        [
            new(AutoStopPreset.Never, "Never"),
            new(AutoStopPreset.OneHour, "Stop after 1 hour"),
            new(AutoStopPreset.TwoHours, "Stop after 2 hours"),
            new(AutoStopPreset.FourHours, "Stop after 4 hours"),
        ];

        PrimaryActionCommand = new RelayCommand(TogglePrimaryAction);
        TrayToggleCommand = new RelayCommand(TogglePauseResumeOrStart);
        DismissNoticeCommand = new RelayCommand(DismissNotice);
        StartTutorialCommand = new RelayCommand(StartTutorial);
        DismissFirstLaunchTutorialCommand = new RelayCommand(DismissFirstLaunchTutorial);
        RunTutorialPreviewCommand = new RelayCommand(RunTutorialPreview);
        TutorialBackCommand = new RelayCommand(TutorialBack, () => _tutorial.CanGoBack);
        TutorialNextCommand = new RelayCommand(TutorialNext);
        TutorialSkipCommand = new RelayCommand(ExitTutorial);
        CheckForUpdatesCommand = new RelayCommand(() => _ = CheckForUpdatesAsync(silentIfUpToDateOrFailed: false), () => !_isCheckingForUpdates && !_isDownloadingUpdate);
        InstallAvailableUpdateCommand = new RelayCommand(() => _ = InstallAvailableUpdateAsync(), () => _availableUpdate is not null && !_isDownloadingUpdate);
        DismissAvailableUpdateCommand = new RelayCommand(DismissAvailableUpdate, () => !_isDownloadingUpdate);

        _stateMachine.StateChanged += OnStateChanged;
        _stateMachine.NoticeRaised += OnNoticeRaised;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<AppLifecycleState>? LifecycleStateUpdated;

    public IReadOnlyList<OptionItem<IntervalPreset>> IntervalOptions { get; }
    public IReadOnlyList<OptionItem<AutoStopPreset>> AutoStopOptions { get; }

    public ICommand PrimaryActionCommand { get; }
    public ICommand TrayToggleCommand { get; }
    public ICommand DismissNoticeCommand { get; }
    public ICommand StartTutorialCommand { get; }
    public ICommand DismissFirstLaunchTutorialCommand { get; }
    public ICommand RunTutorialPreviewCommand { get; }
    public ICommand TutorialBackCommand { get; }
    public ICommand TutorialNextCommand { get; }
    public ICommand TutorialSkipCommand { get; }
    public ICommand CheckForUpdatesCommand { get; }
    public ICommand InstallAvailableUpdateCommand { get; }
    public ICommand DismissAvailableUpdateCommand { get; }

    public string CurrentVersionText => $"v{_currentVersion.ToString(3)}";

    public bool IsCheckingForUpdates
    {
        get => _isCheckingForUpdates;
        private set
        {
            if (_isCheckingForUpdates == value)
            {
                return;
            }

            _isCheckingForUpdates = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CheckUpdatesButtonText));
            ((RelayCommand)CheckForUpdatesCommand).RaiseCanExecuteChanged();
        }
    }

    public bool IsDownloadingUpdate
    {
        get => _isDownloadingUpdate;
        private set
        {
            if (_isDownloadingUpdate == value)
            {
                return;
            }

            _isDownloadingUpdate = value;
            OnPropertyChanged();
            ((RelayCommand)CheckForUpdatesCommand).RaiseCanExecuteChanged();
            ((RelayCommand)InstallAvailableUpdateCommand).RaiseCanExecuteChanged();
            ((RelayCommand)DismissAvailableUpdateCommand).RaiseCanExecuteChanged();
        }
    }

    public bool HasAvailableUpdate => _availableUpdate is not null;

    public string? UpdatePromptMessage
    {
        get => _updatePromptMessage;
        private set
        {
            if (_updatePromptMessage == value)
            {
                return;
            }

            _updatePromptMessage = value;
            OnPropertyChanged();
        }
    }

    public string CheckUpdatesButtonText => _isCheckingForUpdates ? "Checking..." : "Check for updates";

    public AppLifecycleState CurrentState => _stateMachine.State;

    public bool IsActiveOrYielding =>
        CurrentState is AppLifecycleState.Active or AppLifecycleState.YieldingToUser;

    public bool HasSeenCloseToTrayTip => _settings.HasSeenCloseToTrayTip;

    public bool ShowFirstLaunchBanner =>
        !_settings.HasSeenFirstLaunchTutorial && !IsTutorialActive;

    public string StatusText => CurrentState switch
    {
        AppLifecycleState.Active => "Running",
        AppLifecycleState.YieldingToUser => "Waiting while you work",
        AppLifecycleState.Paused => "Paused",
        AppLifecycleState.Tutorial => "Tutorial",
        _ => "Stopped",
    };

    public string StatusGlyph => CurrentState switch
    {
        AppLifecycleState.Active => "▶",
        AppLifecycleState.YieldingToUser => "◆",
        AppLifecycleState.Paused => "❚❚",
        AppLifecycleState.Tutorial => "★",
        _ => "■",
    };

    public string StatusBgBrushKey => CurrentState switch
    {
        AppLifecycleState.Active => "StatusActiveBgBrush",
        AppLifecycleState.YieldingToUser => "StatusYieldingBgBrush",
        AppLifecycleState.Paused => "StatusPausedBgBrush",
        AppLifecycleState.Tutorial => "StatusTutorialBgBrush",
        _ => "StatusIdleBgBrush",
    };

    public string StatusFgBrushKey => CurrentState switch
    {
        AppLifecycleState.Active => "StatusActiveFgBrush",
        AppLifecycleState.YieldingToUser => "StatusYieldingFgBrush",
        AppLifecycleState.Paused => "StatusPausedFgBrush",
        AppLifecycleState.Tutorial => "StatusTutorialFgBrush",
        _ => "StatusIdleFgBrush",
    };

    public string StatusAutomationName => $"Status: {StatusText}";

    public string PrimaryButtonText => CurrentState switch
    {
        AppLifecycleState.Active or AppLifecycleState.YieldingToUser => "Stop",
        AppLifecycleState.Paused => "Resume",
        _ => "Start",
    };

    public string PrimaryButtonGlyph => CurrentState switch
    {
        AppLifecycleState.Active or AppLifecycleState.YieldingToUser => "■",
        _ => "▶",
    };

    public string PrimaryButtonAutomationName => CurrentState switch
    {
        AppLifecycleState.Active or AppLifecycleState.YieldingToUser => "Stop keeping computer awake",
        AppLifecycleState.Paused => "Resume keeping computer awake",
        _ => "Start keeping computer awake",
    };

    public string HelperSubtitle => CurrentState switch
    {
        AppLifecycleState.Active => "Keeping your computer awake with gentle nudges.",
        AppLifecycleState.YieldingToUser => "Stepping aside while you use your mouse or keyboard.",
        AppLifecycleState.Paused => _stateMachine.PauseReason == PauseReason.SessionLock
            ? "Paused while your screen is locked. Resumes when you unlock."
            : "Paused. Click Resume whenever you're ready.",
        AppLifecycleState.Tutorial => "Follow the steps below to learn how Mouse Mover works.",
        _ => "Click Start to keep your computer awake and Teams Available.",
    };

    public bool HasNotice => !string.IsNullOrWhiteSpace(_noticeMessage);

    public string? NoticeMessage
    {
        get => _noticeMessage;
        private set
        {
            if (_noticeMessage == value)
            {
                return;
            }

            _noticeMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasNotice));
        }
    }

    public IntervalPreset SelectedInterval
    {
        get => _settings.IntervalPreset;
        set
        {
            if (_settings.IntervalPreset == value)
            {
                return;
            }

            _settings = _settings with { IntervalPreset = value };
            _stateMachine.UpdateSettings(_settings);
            PersistSettings();
            OnPropertyChanged();
        }
    }

    public AutoStopPreset SelectedAutoStop
    {
        get => _settings.AutoStopPreset;
        set
        {
            if (_settings.AutoStopPreset == value)
            {
                return;
            }

            _settings = _settings with { AutoStopPreset = value };
            _stateMachine.UpdateSettings(_settings);
            PersistSettings();
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => _settings.StartWithWindows;
        set
        {
            if (_settings.StartWithWindows == value)
            {
                return;
            }

            StartupChangeResult result = _startupManager.SetEnabled(value);
            _settings = _settings with { StartWithWindows = result.IsEnabled };
            _stateMachine.UpdateSettings(_settings);
            PersistSettings();
            _logger.LogInfo($"StartupToggled:{result.IsEnabled}");

            if (!result.Succeeded && !string.IsNullOrWhiteSpace(result.NoticeMessage))
            {
                NoticeMessage = result.NoticeMessage;
            }

            OnPropertyChanged();
        }
    }

    public bool IsTutorialActive => _tutorial.IsActive;
    public string TutorialStepIndicator => _tutorial.IsActive
        ? $"Step {_tutorial.CurrentStep.StepNumber} of {_tutorial.CurrentStep.TotalSteps}"
        : string.Empty;
    public string TutorialTitle => _tutorial.IsActive ? _tutorial.CurrentStep.Title : string.Empty;
    public string TutorialDescription => _tutorial.IsActive ? _tutorial.CurrentStep.Description : string.Empty;
    public string TutorialTargetId => _tutorial.IsActive ? _tutorial.CurrentStep.TargetId : string.Empty;
    public bool IsTutorialInteractiveStep => _tutorial.IsActive && _tutorial.CurrentStep.IsInteractive;
    public bool HasCompletedTutorialPreview => _tutorial.InteractiveStepCompleted;
    public bool CanTutorialGoBack => _tutorial.CanGoBack;
    public string TutorialNextButtonText => _tutorial.IsLastStep ? "Done" : "Next";
    public string TutorialAutomationName => _tutorial.IsActive
        ? $"Tutorial step {_tutorial.CurrentStep.StepNumber} of {_tutorial.CurrentStep.TotalSteps}: {_tutorial.CurrentStep.Title}"
        : string.Empty;
    public bool IsStep4IllustrationVisible => _tutorial.IsActive && _tutorial.CurrentStep.StepNumber == 4;
    public bool IsStep5IllustrationVisible => _tutorial.IsActive && _tutorial.CurrentStep.StepNumber == 5;

    public void MarkCloseToTrayTipSeen()
    {
        if (_settings.HasSeenCloseToTrayTip)
        {
            return;
        }

        _settings = _settings with { HasSeenCloseToTrayTip = true };
        PersistSettings();
    }

    public void StartTutorial()
    {
        if (_tutorial.IsActive)
        {
            return;
        }

        if (!_settings.HasSeenFirstLaunchTutorial)
        {
            _settings = _settings with { HasSeenFirstLaunchTutorial = true };
            PersistSettings();
        }

        AppLifecycleState prior = _stateMachine.State;
        _tutorial.Start(_settings, prior);
        _stateMachine.EnterTutorial();
        _logger.LogInfo("TutorialStarted");
        NotifyTutorialChanged();
        OnPropertyChanged(nameof(ShowFirstLaunchBanner));
    }

    public void HandleTutorialEscape()
    {
        if (_tutorial.IsActive)
        {
            ExitTutorial();
        }
    }

    public void HandleTutorialAdvanceKey()
    {
        if (!_tutorial.IsActive)
        {
            return;
        }

        if (_tutorial.CurrentStep.IsInteractive && !_tutorial.InteractiveStepCompleted)
        {
            RunTutorialPreview();
            return;
        }

        TutorialNext();
    }

    private void TogglePrimaryAction()
    {
        if (_tutorial.IsActive && _tutorial.CurrentStep.IsInteractive)
        {
            RunTutorialPreview();
            return;
        }

        switch (_stateMachine.State)
        {
            case AppLifecycleState.Active:
            case AppLifecycleState.YieldingToUser:
                _stateMachine.RequestStop();
                break;
            case AppLifecycleState.Paused:
                _stateMachine.RequestResume();
                break;
            default:
                _stateMachine.RequestStart();
                break;
        }
    }

    private void TogglePauseResumeOrStart()
    {
        switch (_stateMachine.State)
        {
            case AppLifecycleState.Active:
            case AppLifecycleState.YieldingToUser:
                _stateMachine.RequestPause();
                break;
            case AppLifecycleState.Paused:
                _stateMachine.RequestResume();
                break;
            default:
                _stateMachine.RequestStart();
                break;
        }
    }

    public void DismissNotice() => NoticeMessage = null;

    public Task CheckForUpdatesOnStartupAsync()
        => CheckForUpdatesAsync(silentIfUpToDateOrFailed: true);

    public async Task CheckForUpdatesAsync(bool silentIfUpToDateOrFailed)
    {
        if (_disposed || _isCheckingForUpdates || _isDownloadingUpdate)
        {
            return;
        }

        _dispatchToUi(() => IsCheckingForUpdates = true);
        UpdateCheckResult result;
        try
        {
            result = await _updateService.CheckForUpdatesAsync(_currentVersion).ConfigureAwait(false);
        }
        finally
        {
            _dispatchToUi(() =>
            {
                if (!_disposed)
                {
                    IsCheckingForUpdates = false;
                }
            });
        }

        _dispatchToUi(() =>
        {
            if (_disposed)
            {
                return;
            }

            if (result.Status == UpdateCheckStatus.UpdateAvailable && result.AvailableRelease is not null)
            {
                _availableUpdate = result.AvailableRelease;
                UpdatePromptMessage = result.PlainEnglishMessage;
                OnPropertyChanged(nameof(HasAvailableUpdate));
                ((RelayCommand)InstallAvailableUpdateCommand).RaiseCanExecuteChanged();
                _logger.LogInfo($"UpdateAvailable:{result.AvailableRelease.TagName}");
            }
            else if (!silentIfUpToDateOrFailed)
            {
                NoticeMessage = result.PlainEnglishMessage;
            }
        });
    }

    private async Task InstallAvailableUpdateAsync()
    {
        UpdateReleaseInfo? release = _availableUpdate;
        if (_disposed || release is null || _isDownloadingUpdate)
        {
            return;
        }

        _dispatchToUi(() =>
        {
            IsDownloadingUpdate = true;
            UpdatePromptMessage = $"Downloading and verifying v{release.Version.ToString(3)}...";
        });

        UpdateDownloadResult download = await _updateService.DownloadAndVerifyInstallerAsync(release)
            .ConfigureAwait(false);

        _dispatchToUi(() =>
        {
            if (_disposed)
            {
                return;
            }

            IsDownloadingUpdate = false;
            if (!download.Succeeded || string.IsNullOrWhiteSpace(download.VerifiedFilePath))
            {
                UpdatePromptMessage = release is not null
                    ? $"Version v{release.Version.ToString(3)} is available (you have v{_currentVersion.ToString(3)}). Would you like to update?"
                    : null;
                NoticeMessage = download.PlainEnglishError
                    ?? "Couldn't download the update right now. Please try again.";
                _logger.LogWarning("UpdateDownloadFailed");
                return;
            }

            if (_updateService.LaunchVerifiedInstaller(download.VerifiedFilePath))
            {
                _logger.LogInfo($"UpdateInstallerLaunched:{release.TagName}");
                _requestQuitForUpdate();
            }
            else
            {
                NoticeMessage = "We downloaded the update, but couldn't start the installer. Please try again.";
                _logger.LogWarning("UpdateLaunchFailed");
            }
        });
    }

    private void DismissAvailableUpdate()
    {
        _availableUpdate = null;
        UpdatePromptMessage = null;
        OnPropertyChanged(nameof(HasAvailableUpdate));
        ((RelayCommand)InstallAvailableUpdateCommand).RaiseCanExecuteChanged();
    }

    private void DismissFirstLaunchTutorial()
    {
        _settings = _settings with { HasSeenFirstLaunchTutorial = true };
        PersistSettings();
        OnPropertyChanged(nameof(ShowFirstLaunchBanner));
    }

    private void RunTutorialPreview()
    {
        if (_stateMachine.RunTutorialPreviewNudge())
        {
            _tutorial.MarkInteractiveStepCompleted();
            OnPropertyChanged(nameof(HasCompletedTutorialPreview));
        }
    }

    private void TutorialBack()
    {
        if (_tutorial.Back())
        {
            NotifyTutorialChanged();
        }
    }

    private void TutorialNext()
    {
        if (!_tutorial.Next())
        {
            RestoreAfterTutorial();
            return;
        }

        NotifyTutorialChanged();
    }

    private void ExitTutorial()
    {
        _ = _tutorial.Skip();
        RestoreAfterTutorial();
    }

    private void RestoreAfterTutorial()
    {
        UserSettings? snapshot = _tutorial.SettingsSnapshot;
        if (snapshot is not null)
        {
            _settings = snapshot;
        }

        _stateMachine.ExitTutorial();
        _logger.LogInfo("TutorialExited");
        NotifyTutorialChanged();
        NotifySettingsChanged();
        OnPropertyChanged(nameof(ShowFirstLaunchBanner));
    }

    private void PersistSettings()
    {
        SettingsSaveResult result = _settingsStore.Save(_settings);
        if (!result.Succeeded && !string.IsNullOrWhiteSpace(result.NoticeMessage))
        {
            NoticeMessage = result.NoticeMessage;
            _logger.LogWarning("SettingsSaveFailed");
        }
    }

    private void OnStateChanged(object? sender, StateChangedEventArgs e)
    {
        _logger.LogInfo($"StateChanged:{e.PreviousState}->{e.NewState}");
        _dispatchToUi(() =>
        {
            if (_disposed)
            {
                return;
            }

            NotifyStateChanged();
            LifecycleStateUpdated?.Invoke(this, e.NewState);
        });
    }

    private void OnNoticeRaised(object? sender, UserNotice notice)
    {
        _dispatchToUi(() =>
        {
            if (_disposed)
            {
                return;
            }

            NoticeMessage = notice.Message;
            _logger.LogWarning($"NoticeRaised:{notice.Severity}");
        });
    }

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(CurrentState));
        OnPropertyChanged(nameof(IsActiveOrYielding));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusGlyph));
        OnPropertyChanged(nameof(StatusBgBrushKey));
        OnPropertyChanged(nameof(StatusFgBrushKey));
        OnPropertyChanged(nameof(StatusAutomationName));
        OnPropertyChanged(nameof(PrimaryButtonText));
        OnPropertyChanged(nameof(PrimaryButtonGlyph));
        OnPropertyChanged(nameof(PrimaryButtonAutomationName));
        OnPropertyChanged(nameof(HelperSubtitle));
    }

    private void NotifySettingsChanged()
    {
        OnPropertyChanged(nameof(SelectedInterval));
        OnPropertyChanged(nameof(SelectedAutoStop));
        OnPropertyChanged(nameof(StartWithWindows));
    }

    private void NotifyTutorialChanged()
    {
        OnPropertyChanged(nameof(IsTutorialActive));
        OnPropertyChanged(nameof(TutorialStepIndicator));
        OnPropertyChanged(nameof(TutorialTitle));
        OnPropertyChanged(nameof(TutorialDescription));
        OnPropertyChanged(nameof(TutorialTargetId));
        OnPropertyChanged(nameof(IsTutorialInteractiveStep));
        OnPropertyChanged(nameof(HasCompletedTutorialPreview));
        OnPropertyChanged(nameof(CanTutorialGoBack));
        OnPropertyChanged(nameof(TutorialNextButtonText));
        OnPropertyChanged(nameof(TutorialAutomationName));
        OnPropertyChanged(nameof(IsStep4IllustrationVisible));
        OnPropertyChanged(nameof(IsStep5IllustrationVisible));
        ((RelayCommand)TutorialBackCommand).RaiseCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stateMachine.StateChanged -= OnStateChanged;
        _stateMachine.NoticeRaised -= OnNoticeRaised;
    }
}
