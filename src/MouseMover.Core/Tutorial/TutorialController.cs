using MouseMover.Core.Lifecycle;
using MouseMover.Core.Settings;

namespace MouseMover.Core.Tutorial;

/// <summary>
/// Manages the 5-step interactive spotlight tutorial storyboard with non-destructive
/// snapshots so replaying never resets or overwrites saved user settings.
/// </summary>
public sealed class TutorialController
{
    public const int TotalSteps = 5;

    private static readonly IReadOnlyList<TutorialStepDefinition> StepDefinitions =
    [
        new(
            StepNumber: 1,
            TotalSteps: TotalSteps,
            TargetId: "PrimaryStartStopButton",
            Title: "Start with one click",
            Description:
                "Click Start (or press Try a gentle nudge) to keep your computer awake and Microsoft Teams showing Available. Don't worry—your mouse barely moves and returns right where it started.",
            IsInteractive: true),
        new(
            StepNumber: 2,
            TotalSteps: TotalSteps,
            TargetId: "TimingAndAutoStopPanel",
            Title: "Pick your pace",
            Description:
                "Choose how often you'd like a gentle nudge—Every 3 minutes works great for most people. You can also set an Auto-stop timer so it turns itself off after 1, 2, or 4 hours.",
            IsInteractive: false),
        new(
            StepNumber: 3,
            TotalSteps: TotalSteps,
            TargetId: "StatusPill",
            Title: "It steps aside when you work",
            Description:
                "Whenever you move your mouse or type, Mouse Mover immediately pauses and shows Waiting while you work. It only starts nudging again after 15 seconds of stillness.",
            IsInteractive: false),
        new(
            StepNumber: 4,
            TotalSteps: TotalSteps,
            TargetId: "WindowHeaderTaskbarIllustration",
            Title: "Minimize vs. Close",
            Description:
                "Minimizing keeps Mouse Mover right on your taskbar with quick hover controls. Closing tucks it neatly into the corner tray—on Windows 11, check the little ^ arrow near the clock if you don't see it.",
            IsInteractive: false),
        new(
            StepNumber: 5,
            TotalSteps: TotalSteps,
            TargetId: "PinToTaskbarIllustration",
            Title: "Keep it one click away",
            Description:
                "Want Mouse Mover always easy to find? Right-click its icon on your taskbar and choose Pin to taskbar.",
            IsInteractive: false),
    ];

    private bool _isActive;
    private int _currentIndex;
    private bool _interactiveStepCompleted;
    private UserSettings? _settingsSnapshot;
    private AppLifecycleState? _priorStateSnapshot;

    public IReadOnlyList<TutorialStepDefinition> Steps => StepDefinitions;

    public bool IsActive => _isActive;
    public int StepIndex => _currentIndex;
    public TutorialStepDefinition CurrentStep => StepDefinitions[_currentIndex];
    public bool CanGoBack => _isActive && _currentIndex > 0;
    public bool CanGoNext => _isActive && _currentIndex < StepDefinitions.Count - 1;
    public bool IsLastStep => _isActive && _currentIndex == StepDefinitions.Count - 1;
    public bool InteractiveStepCompleted => _interactiveStepCompleted;
    public UserSettings? SettingsSnapshot => _settingsSnapshot;
    public AppLifecycleState? PriorStateSnapshot => _priorStateSnapshot;

    public void Start(UserSettings currentSettings, AppLifecycleState priorState)
    {
        ArgumentNullException.ThrowIfNull(currentSettings);
        _isActive = true;
        _currentIndex = 0;
        _interactiveStepCompleted = false;
        _settingsSnapshot = currentSettings;
        _priorStateSnapshot = priorState;
    }

    public void Replay(UserSettings currentSettings, AppLifecycleState priorState)
        => Start(currentSettings, priorState);

    public bool Next()
    {
        if (!_isActive)
        {
            return false;
        }

        if (_currentIndex < StepDefinitions.Count - 1)
        {
            _currentIndex++;
            return true;
        }

        Complete();
        return false;
    }

    public bool Back()
    {
        if (!_isActive || _currentIndex == 0)
        {
            return false;
        }

        _currentIndex--;
        return true;
    }

    public void MarkInteractiveStepCompleted()
    {
        if (_isActive && CurrentStep.IsInteractive)
        {
            _interactiveStepCompleted = true;
        }
    }

    public UserSettings? Skip() => ExitAndReturnSnapshot();

    public UserSettings? Complete() => ExitAndReturnSnapshot();

    private UserSettings? ExitAndReturnSnapshot()
    {
        UserSettings? snapshot = _settingsSnapshot;
        _isActive = false;
        _currentIndex = 0;
        _settingsSnapshot = null;
        _priorStateSnapshot = null;
        return snapshot;
    }
}
