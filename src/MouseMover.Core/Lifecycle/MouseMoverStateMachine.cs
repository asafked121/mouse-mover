using MouseMover.Core.Abstractions;
using MouseMover.Core.Scheduling;
using MouseMover.Core.Settings;

namespace MouseMover.Core.Lifecycle;

/// <summary>
/// Explicit finite state machine owning lifecycle transitions, sleep-assertion ownership,
/// jittered nudge scheduling, Auto-Stop countdown, session lock/unlock handling, and
/// hook-free self-input disambiguation.
/// </summary>
public sealed class MouseMoverStateMachine : IDisposable
{
    public const string AutoStopExpiredNotice =
        "Mouse Mover stopped automatically because your timer finished.";

    public const string PowerAssertionFailedNotice =
        "Windows couldn't keep the display awake right now. Gentle nudges will still run.";

    private readonly IInputSimulator _inputSimulator;
    private readonly IIdleTimeProvider _idleTime;
    private readonly IPowerAssertion _powerAssertion;
    private readonly IClock _clock;
    private readonly IRandomProvider _random;
    private readonly ISessionStateMonitor _sessionMonitor;
    private readonly MotionPatternGenerator _motionGenerator = new();

    private readonly object _sync = new();

    private UserSettings _settings;
    private AppLifecycleState _state = AppLifecycleState.Idle;
    private PauseReason _pauseReason = PauseReason.None;
    private AppLifecycleState? _preTutorialState;
    private UserSettings? _preTutorialSettings;

    private bool _powerAssertionHeld;
    private bool _disposed;

    private IDisposable? _nudgeTimer;
    private IDisposable? _pollTimer;
    private IDisposable? _autoStopTimer;
    private IDisposable? _motionStepTimer;

    private DateTimeOffset? _nextNudgeAtUtc;
    private DateTimeOffset? _autoStopDeadlineUtc;
    private DateTimeOffset? _absorptionGuardUntilUtc;
    private uint? _lastTrackedInputTick;

    public MouseMoverStateMachine(
        IInputSimulator inputSimulator,
        IIdleTimeProvider idleTime,
        IPowerAssertion powerAssertion,
        IClock clock,
        IRandomProvider random,
        ISessionStateMonitor sessionMonitor,
        UserSettings? initialSettings = null)
    {
        _inputSimulator = inputSimulator ?? throw new ArgumentNullException(nameof(inputSimulator));
        _idleTime = idleTime ?? throw new ArgumentNullException(nameof(idleTime));
        _powerAssertion = powerAssertion ?? throw new ArgumentNullException(nameof(powerAssertion));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _sessionMonitor = sessionMonitor ?? throw new ArgumentNullException(nameof(sessionMonitor));
        _settings = SettingsValidator.Clamp(initialSettings ?? UserSettings.Default);

        _sessionMonitor.SessionLocked += OnSessionLocked;
        _sessionMonitor.SessionUnlocked += OnSessionUnlocked;
    }

    public AppLifecycleState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    public PauseReason PauseReason
    {
        get
        {
            lock (_sync)
            {
                return _pauseReason;
            }
        }
    }

    public UserSettings Settings
    {
        get
        {
            lock (_sync)
            {
                return _settings;
            }
        }
    }

    public DateTimeOffset? NextNudgeAtUtc
    {
        get
        {
            lock (_sync)
            {
                return _nextNudgeAtUtc;
            }
        }
    }

    public DateTimeOffset? AutoStopDeadlineUtc
    {
        get
        {
            lock (_sync)
            {
                return _autoStopDeadlineUtc;
            }
        }
    }

    public bool IsPowerAssertionHeld
    {
        get
        {
            lock (_sync)
            {
                return _powerAssertionHeld;
            }
        }
    }

    public event EventHandler<StateChangedEventArgs>? StateChanged;
    public event EventHandler<UserNotice>? NoticeRaised;

    public void UpdateSettings(UserSettings newSettings)
    {
        ArgumentNullException.ThrowIfNull(newSettings);
        UserSettings clamped = SettingsValidator.Clamp(newSettings);

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state == AppLifecycleState.Tutorial)
            {
                return;
            }

            bool intervalChanged = _settings.IntervalPreset != clamped.IntervalPreset;
            bool autoStopChanged = _settings.AutoStopPreset != clamped.AutoStopPreset;
            _settings = clamped;

            if (_state == AppLifecycleState.Active && intervalChanged)
            {
                ScheduleNextNudgeLocked();
            }

            if (_state is AppLifecycleState.Active or AppLifecycleState.YieldingToUser && autoStopChanged)
            {
                ConfigureAutoStopLocked(resetDeadline: true);
            }
        }
    }

    public void RequestStart()
    {
        StateChangedEventArgs? change = null;
        UserNotice? notice = null;

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state is AppLifecycleState.Active or AppLifecycleState.Tutorial)
            {
                return;
            }

            if (_sessionMonitor.IsSessionLocked)
            {
                ReleasePowerAssertionLocked();
                CancelAllTimersLocked();
                change = TransitionLocked(AppLifecycleState.Paused, PauseReason.SessionLock);
            }
            else
            {
                notice = AcquirePowerAssertionLocked();
                ConfigureAutoStopLocked(resetDeadline: true);
                _lastTrackedInputTick = _idleTime.GetLastInputTick();
                _absorptionGuardUntilUtc = _clock.UtcNow + NudgeTimingPolicy.AbsorptionGuard;
                change = TransitionLocked(AppLifecycleState.Active, PauseReason.None);
                ScheduleNextNudgeLocked();
                ScheduleNextPollLocked();
            }
        }

        RaiseNotifications(change, notice);
    }

    public void RequestStop()
    {
        StateChangedEventArgs? change = null;

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state is AppLifecycleState.Idle or AppLifecycleState.Tutorial)
            {
                return;
            }

            CancelAllTimersLocked();
            _autoStopDeadlineUtc = null;
            _lastTrackedInputTick = null;
            _absorptionGuardUntilUtc = null;
            ReleasePowerAssertionLocked();
            change = TransitionLocked(AppLifecycleState.Idle, PauseReason.None);
        }

        RaiseNotifications(change, null);
    }

    public void RequestPause()
    {
        StateChangedEventArgs? change = null;

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state is AppLifecycleState.Paused or AppLifecycleState.Tutorial)
            {
                return;
            }

            CancelNudgeAndPollLocked();
            CancelAutoStopLocked();
            _autoStopDeadlineUtc = null;
            _lastTrackedInputTick = null;
            _absorptionGuardUntilUtc = null;
            ReleasePowerAssertionLocked();
            change = TransitionLocked(AppLifecycleState.Paused, PauseReason.UserPaused);
        }

        RaiseNotifications(change, null);
    }

    public void RequestResume()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_state != AppLifecycleState.Paused)
            {
                return;
            }
        }

        RequestStart();
    }

    public void EnterTutorial()
    {
        StateChangedEventArgs? change = null;

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state == AppLifecycleState.Tutorial)
            {
                return;
            }

            _preTutorialState = _state;
            _preTutorialSettings = _settings;

            CancelAllTimersLocked();
            _autoStopDeadlineUtc = null;
            _lastTrackedInputTick = null;
            _absorptionGuardUntilUtc = null;
            ReleasePowerAssertionLocked();

            change = TransitionLocked(AppLifecycleState.Tutorial, PauseReason.None);
        }

        RaiseNotifications(change, null);
    }

    public void ExitTutorial()
    {
        StateChangedEventArgs? change = null;
        UserNotice? notice = null;

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state != AppLifecycleState.Tutorial)
            {
                return;
            }

            CancelMotionStepTimerLocked();

            AppLifecycleState priorState = _preTutorialState ?? AppLifecycleState.Idle;
            _settings = _preTutorialSettings ?? _settings;
            _preTutorialState = null;
            _preTutorialSettings = null;

            if (priorState is AppLifecycleState.Active or AppLifecycleState.YieldingToUser)
            {
                if (_sessionMonitor.IsSessionLocked)
                {
                    ReleasePowerAssertionLocked();
                    change = TransitionLocked(AppLifecycleState.Paused, PauseReason.SessionLock);
                }
                else
                {
                    notice = AcquirePowerAssertionLocked();
                    ConfigureAutoStopLocked(resetDeadline: true);
                    _lastTrackedInputTick = _idleTime.GetLastInputTick();
                    _absorptionGuardUntilUtc = _clock.UtcNow + NudgeTimingPolicy.AbsorptionGuard;
                    change = TransitionLocked(AppLifecycleState.Active, PauseReason.None);
                    ScheduleNextNudgeLocked();
                    ScheduleNextPollLocked();
                }
            }
            else if (priorState == AppLifecycleState.Paused)
            {
                ReleasePowerAssertionLocked();
                change = TransitionLocked(AppLifecycleState.Paused, PauseReason.UserPaused);
            }
            else
            {
                ReleasePowerAssertionLocked();
                change = TransitionLocked(AppLifecycleState.Idle, PauseReason.None);
            }
        }

        RaiseNotifications(change, notice);
    }

    public bool RunTutorialPreviewNudge()
    {
        IReadOnlyList<MotionStep> steps;

        lock (_sync)
        {
            ThrowIfDisposed();

            if (_state != AppLifecycleState.Tutorial)
            {
                return false;
            }

            CancelMotionStepTimerLocked();
            steps = MotionPatternGenerator.CreateTutorialPreviewNudge();
        }

        ExecuteMotionSteps(steps, stepIndex: 0, expectedState: AppLifecycleState.Tutorial, isNormalNudge: false);
        return true;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _sessionMonitor.SessionLocked -= OnSessionLocked;
            _sessionMonitor.SessionUnlocked -= OnSessionUnlocked;
            CancelAllTimersLocked();
            ReleasePowerAssertionLocked();
            _state = AppLifecycleState.Idle;
            _pauseReason = PauseReason.None;
        }
    }

    private void OnSessionLocked(object? sender, EventArgs e)
    {
        StateChangedEventArgs? change = null;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (_state is not (AppLifecycleState.Active or AppLifecycleState.YieldingToUser))
            {
                return;
            }

            CancelAllTimersLocked();
            _lastTrackedInputTick = null;
            _absorptionGuardUntilUtc = null;
            ReleasePowerAssertionLocked();
            change = TransitionLocked(AppLifecycleState.Paused, PauseReason.SessionLock);
        }

        RaiseNotifications(change, null);
    }

    private void OnSessionUnlocked(object? sender, EventArgs e)
    {
        StateChangedEventArgs? change = null;
        UserNotice? notice = null;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (_state != AppLifecycleState.Paused || _pauseReason != PauseReason.SessionLock)
            {
                return;
            }

            notice = AcquirePowerAssertionLocked();
            ConfigureAutoStopLocked(resetDeadline: false);
            _lastTrackedInputTick = _idleTime.GetLastInputTick();
            _absorptionGuardUntilUtc = _clock.UtcNow + NudgeTimingPolicy.AbsorptionGuard;
            change = TransitionLocked(AppLifecycleState.Active, PauseReason.None);
            ScheduleNextNudgeLocked();
            ScheduleNextPollLocked();
        }

        RaiseNotifications(change, notice);
    }

    private void OnNudgeTimerFired()
    {
        StateChangedEventArgs? change = null;
        IReadOnlyList<MotionStep>? stepsToRun = null;

        lock (_sync)
        {
            if (_disposed || _state != AppLifecycleState.Active)
            {
                return;
            }

            _nudgeTimer = null;
            _nextNudgeAtUtc = null;

            uint elapsedMs = IdleTickMath.ElapsedMilliseconds(_idleTime.GetCurrentTick(), _idleTime.GetLastInputTick());
            if (elapsedMs < (uint)NudgeTimingPolicy.YieldGracePeriod.TotalMilliseconds)
            {
                change = TransitionLocked(AppLifecycleState.YieldingToUser, PauseReason.None);
            }
            else
            {
                stepsToRun = _motionGenerator.CreateNormalNudge(_random);
            }
        }

        RaiseNotifications(change, null);

        if (stepsToRun is not null)
        {
            ExecuteMotionSteps(stepsToRun, stepIndex: 0, expectedState: AppLifecycleState.Active, isNormalNudge: true);
        }
    }

    private void ExecuteMotionSteps(
        IReadOnlyList<MotionStep> steps,
        int stepIndex,
        AppLifecycleState expectedState,
        bool isNormalNudge)
    {
        MotionStep step;

        lock (_sync)
        {
            if (_disposed || _state != expectedState)
            {
                return;
            }

            step = steps[stepIndex];
        }

        bool moved = _inputSimulator.MoveRelative(step.Dx, step.Dy);

        lock (_sync)
        {
            if (_disposed || _state != expectedState)
            {
                return;
            }

            if (isNormalNudge && moved)
            {
                // Update guard on every leg so our own micro-motion never triggers YieldingToUser.
                _lastTrackedInputTick = _idleTime.GetLastInputTick();
                _absorptionGuardUntilUtc = _clock.UtcNow + NudgeTimingPolicy.AbsorptionGuard;
            }

            int nextIndex = stepIndex + 1;
            if (nextIndex < steps.Count)
            {
                if (step.DelayAfter > TimeSpan.Zero)
                {
                    _motionStepTimer?.Dispose();
                    _motionStepTimer = _clock.Schedule(
                        step.DelayAfter,
                        () => ExecuteMotionSteps(steps, nextIndex, expectedState, isNormalNudge));
                    return;
                }
            }
            else
            {
                _motionStepTimer = null;
                if (isNormalNudge)
                {
                    _lastTrackedInputTick = _idleTime.GetLastInputTick();
                    _absorptionGuardUntilUtc = _clock.UtcNow + NudgeTimingPolicy.AbsorptionGuard;
                    ScheduleNextNudgeLocked();
                }

                return;
            }
        }

        ExecuteMotionSteps(steps, stepIndex + 1, expectedState, isNormalNudge);
    }

    private void OnIdlePollFired()
    {
        StateChangedEventArgs? change = null;

        lock (_sync)
        {
            if (_disposed || _state is not (AppLifecycleState.Active or AppLifecycleState.YieldingToUser))
            {
                return;
            }

            _pollTimer = null;

            uint currentTick = _idleTime.GetCurrentTick();
            uint lastInputTick = _idleTime.GetLastInputTick();

            if (_state == AppLifecycleState.Active)
            {
                bool pastAbsorptionGuard =
                    _absorptionGuardUntilUtc is null || _clock.UtcNow >= _absorptionGuardUntilUtc.Value;

                if (pastAbsorptionGuard && _lastTrackedInputTick.HasValue && lastInputTick != _lastTrackedInputTick.Value)
                {
                    CancelNudgeAndMotionTimersLocked();
                    _lastTrackedInputTick = lastInputTick;
                    change = TransitionLocked(AppLifecycleState.YieldingToUser, PauseReason.None);
                }
            }
            else if (_state == AppLifecycleState.YieldingToUser)
            {
                uint elapsedMs = IdleTickMath.ElapsedMilliseconds(currentTick, lastInputTick);
                if (elapsedMs >= (uint)NudgeTimingPolicy.YieldGracePeriod.TotalMilliseconds && !_sessionMonitor.IsSessionLocked)
                {
                    _lastTrackedInputTick = lastInputTick;
                    _absorptionGuardUntilUtc = _clock.UtcNow + NudgeTimingPolicy.AbsorptionGuard;
                    change = TransitionLocked(AppLifecycleState.Active, PauseReason.None);
                    ScheduleNextNudgeLocked();
                }
            }

            ScheduleNextPollLocked();
        }

        RaiseNotifications(change, null);
    }

    private void OnAutoStopFired()
    {
        StateChangedEventArgs? change = null;
        UserNotice? notice = null;

        lock (_sync)
        {
            if (_disposed || _state is not (AppLifecycleState.Active or AppLifecycleState.YieldingToUser))
            {
                return;
            }

            CancelAllTimersLocked();
            _autoStopDeadlineUtc = null;
            _lastTrackedInputTick = null;
            _absorptionGuardUntilUtc = null;
            ReleasePowerAssertionLocked();
            change = TransitionLocked(AppLifecycleState.Idle, PauseReason.None);
            notice = new UserNotice(NoticeSeverity.Info, AutoStopExpiredNotice);
        }

        RaiseNotifications(change, notice);
    }

    private void ConfigureAutoStopLocked(bool resetDeadline)
    {
        CancelAutoStopLocked();

        TimeSpan? duration = NudgeTimingPolicy.GetAutoStopDuration(_settings.AutoStopPreset);
        if (duration is null)
        {
            _autoStopDeadlineUtc = null;
            return;
        }

        if (resetDeadline || _autoStopDeadlineUtc is null)
        {
            _autoStopDeadlineUtc = _clock.UtcNow + duration.Value;
        }

        TimeSpan remaining = _autoStopDeadlineUtc.Value - _clock.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        _autoStopTimer = _clock.Schedule(remaining, OnAutoStopFired);
    }

    private void ScheduleNextNudgeLocked()
    {
        _nudgeTimer?.Dispose();
        TimeSpan delay = NudgeTimingPolicy.NextNudgeDelay(_settings.IntervalPreset, _random);
        _nextNudgeAtUtc = _clock.UtcNow + delay;
        _nudgeTimer = _clock.Schedule(delay, OnNudgeTimerFired);
    }

    private void ScheduleNextPollLocked()
    {
        _pollTimer?.Dispose();
        _pollTimer = _clock.Schedule(NudgeTimingPolicy.IdlePollInterval, OnIdlePollFired);
    }

    private UserNotice? AcquirePowerAssertionLocked()
    {
        if (_powerAssertionHeld)
        {
            return null;
        }

        if (_powerAssertion.AcquireKeepAwake())
        {
            _powerAssertionHeld = true;
            return null;
        }

        _powerAssertionHeld = false;
        return new UserNotice(NoticeSeverity.Warning, PowerAssertionFailedNotice);
    }

    private void ReleasePowerAssertionLocked()
    {
        if (!_powerAssertionHeld)
        {
            return;
        }

        _powerAssertion.Release();
        _powerAssertionHeld = false;
    }

    private void CancelAllTimersLocked()
    {
        CancelNudgeAndPollLocked();
        CancelAutoStopLocked();
    }

    private void CancelNudgeAndPollLocked()
    {
        CancelNudgeAndMotionTimersLocked();
        _pollTimer?.Dispose();
        _pollTimer = null;
    }

    private void CancelNudgeAndMotionTimersLocked()
    {
        _nudgeTimer?.Dispose();
        _nudgeTimer = null;
        _nextNudgeAtUtc = null;
        CancelMotionStepTimerLocked();
    }

    private void CancelMotionStepTimerLocked()
    {
        _motionStepTimer?.Dispose();
        _motionStepTimer = null;
    }

    private void CancelAutoStopLocked()
    {
        _autoStopTimer?.Dispose();
        _autoStopTimer = null;
    }

    private StateChangedEventArgs TransitionLocked(AppLifecycleState nextState, PauseReason nextPauseReason)
    {
        AppLifecycleState previous = _state;
        _state = nextState;
        _pauseReason = nextPauseReason;
        return new StateChangedEventArgs(previous, nextState, nextPauseReason);
    }

    private void RaiseNotifications(StateChangedEventArgs? change, UserNotice? notice)
    {
        if (change is not null)
        {
            StateChanged?.Invoke(this, change);
        }

        if (notice is not null)
        {
            NoticeRaised?.Invoke(this, notice);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
