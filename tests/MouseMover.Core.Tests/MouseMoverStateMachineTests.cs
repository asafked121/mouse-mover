using MouseMover.Core.Lifecycle;
using MouseMover.Core.Settings;
using MouseMover.Core.Tests.Fakes;
using Xunit;

namespace MouseMover.Core.Tests;

public sealed class MouseMoverStateMachineTests
{
    private sealed class TestHarness : IDisposable
    {
        public FakeClock Clock { get; } = new();
        public FakeIdleTimeProvider Idle { get; } = new(initialTick: 100_000);
        public FakeInputSimulator Input { get; }
        public FakePowerAssertion Power { get; } = new();
        public FakeRandomProvider Random { get; }
        public FakeSessionStateMonitor Session { get; } = new();
        public MouseMoverStateMachine Machine { get; }
        public List<StateChangedEventArgs> Transitions { get; } = [];
        public List<UserNotice> Notices { get; } = [];

        public TestHarness(UserSettings? settings = null, params int[] randomValues)
        {
            Input = new FakeInputSimulator(Idle);
            Random = new FakeRandomProvider(randomValues.Length > 0 ? randomValues : [0]);
            Machine = new MouseMoverStateMachine(Input, Idle, Power, Clock, Random, Session, settings);
            Machine.StateChanged += (_, args) => Transitions.Add(args);
            Machine.NoticeRaised += (_, notice) => Notices.Add(notice);
        }

        public void AdvanceBoth(TimeSpan duration)
        {
            uint startTick = Idle.CurrentTick;
            DateTimeOffset startClock = Clock.UtcNow;
            DateTimeOffset targetClock = startClock + duration;
            TimeSpan step = TimeSpan.FromMilliseconds(50);

            while (Clock.UtcNow < targetClock)
            {
                TimeSpan remaining = targetClock - Clock.UtcNow;
                TimeSpan chunk = remaining < step ? remaining : step;
                Idle.CurrentTick = unchecked(startTick + (uint)(Clock.UtcNow + chunk - startClock).TotalMilliseconds);
                Clock.Advance(chunk);
            }
        }

        public void Dispose() => Machine.Dispose();
    }

    [Fact]
    public void StartPauseResumeStop_ManagesStateAndPowerAssertionOwnership()
    {
        using TestHarness h = new();

        Assert.Equal(AppLifecycleState.Idle, h.Machine.State);
        Assert.False(h.Power.IsAcquired);

        h.Machine.RequestStart();
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.True(h.Power.IsAcquired);

        h.Machine.RequestPause();
        Assert.Equal(AppLifecycleState.Paused, h.Machine.State);
        Assert.Equal(PauseReason.UserPaused, h.Machine.PauseReason);
        Assert.False(h.Power.IsAcquired);

        h.Machine.RequestResume();
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.True(h.Power.IsAcquired);

        h.Machine.RequestStop();
        Assert.Equal(AppLifecycleState.Idle, h.Machine.State);
        Assert.Equal(PauseReason.None, h.Machine.PauseReason);
        Assert.False(h.Power.IsAcquired);
    }

    [Fact]
    public void ScheduledNudge_ExecutesNetZeroRoundTrip_AndNeverSelfYields()
    {
        UserSettings settings = UserSettings.Default with { IntervalPreset = IntervalPreset.Every1Minute };
        // Random sequence: 45 s wait, sign=0 (+1), legDelay=60 ms, 45 s next wait.
        using TestHarness h = new(settings, 45, 0, 60, 45);

        h.Machine.RequestStart();
        h.AdvanceBoth(TimeSpan.FromSeconds(46));

        Assert.Equal(2, h.Input.Moves.Count);
        Assert.Equal(0, h.Input.Moves.Sum(m => m.Dx));
        Assert.Equal(0, h.Input.Moves.Sum(m => m.Dy));
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.True(h.Power.IsAcquired);

        // Advance well past 500 ms AbsorptionGuard; must STILL remain Active (no self-yield).
        h.AdvanceBoth(TimeSpan.FromSeconds(10));
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
    }

    [Fact]
    public void RealUserInputAfterAbsorptionGuard_ImmediatelyYields_ThenResumesAfter15SecondsIdle()
    {
        using TestHarness h = new();

        h.Machine.RequestStart();
        h.AdvanceBoth(TimeSpan.FromSeconds(2)); // past 500 ms AbsorptionGuard

        h.Idle.SimulateUserInput();
        h.AdvanceBoth(TimeSpan.FromSeconds(1));

        Assert.Equal(AppLifecycleState.YieldingToUser, h.Machine.State);
        Assert.True(h.Power.IsAcquired); // Sleep prevention stays held while yielding.

        h.AdvanceBoth(TimeSpan.FromSeconds(13));
        Assert.Equal(AppLifecycleState.YieldingToUser, h.Machine.State);

        h.AdvanceBoth(TimeSpan.FromSeconds(2));
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
    }

    [Fact]
    public void PreNudgeCheck_WhenUserRecentlyActive_EntersYieldingWithoutNudging()
    {
        UserSettings settings = UserSettings.Default with { IntervalPreset = IntervalPreset.Every1Minute };
        using TestHarness h = new(settings, 45);

        h.Machine.RequestStart();
        h.AdvanceBoth(TimeSpan.FromSeconds(44));
        // User becomes active right before nudge fires (idle = 1 s < 15 s grace).
        h.Idle.SimulateUserInput();
        h.AdvanceBoth(TimeSpan.FromSeconds(1));

        Assert.Equal(AppLifecycleState.YieldingToUser, h.Machine.State);
        Assert.Empty(h.Input.Moves);
    }

    [Fact]
    public void TickWraparound_DuringActiveAndYielding_ResumesReliablyAfter15Seconds()
    {
        using TestHarness h = new();
        h.Idle.CurrentTick = uint.MaxValue - 2_000u;
        h.Idle.LastInputTick = h.Idle.CurrentTick;

        h.Machine.RequestStart();
        h.AdvanceBoth(TimeSpan.FromSeconds(2));
        h.Idle.SimulateUserInput(); // Right near uint.MaxValue
        h.AdvanceBoth(TimeSpan.FromSeconds(1));
        Assert.Equal(AppLifecycleState.YieldingToUser, h.Machine.State);

        h.AdvanceBoth(TimeSpan.FromSeconds(15));
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
    }

    [Fact]
    public void AutoStopTimer_StopsAndReleasesPowerAssertion_InBothActiveAndYielding()
    {
        UserSettings settings = UserSettings.Default with { AutoStopPreset = AutoStopPreset.OneHour };
        using TestHarness h = new(settings);

        h.Machine.RequestStart();
        h.AdvanceBoth(TimeSpan.FromSeconds(2));
        h.Idle.SimulateUserInput();
        h.AdvanceBoth(TimeSpan.FromSeconds(1));
        Assert.Equal(AppLifecycleState.YieldingToUser, h.Machine.State);

        h.AdvanceBoth(TimeSpan.FromHours(1));

        Assert.Equal(AppLifecycleState.Idle, h.Machine.State);
        Assert.False(h.Power.IsAcquired);
        Assert.Contains(h.Notices, n => n.Message == MouseMoverStateMachine.AutoStopExpiredNotice);
    }

    [Fact]
    public void SessionLockAndUnlock_PausesAndResumesOnlyWhenLockedWhileRunning()
    {
        using TestHarness h = new();

        h.Machine.RequestStart();
        h.Session.Lock();
        Assert.Equal(AppLifecycleState.Paused, h.Machine.State);
        Assert.Equal(PauseReason.SessionLock, h.Machine.PauseReason);
        Assert.False(h.Power.IsAcquired);

        h.Session.Unlock();
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.True(h.Power.IsAcquired);

        // User pause must NOT auto-resume on unlock.
        h.Machine.RequestPause();
        Assert.Equal(PauseReason.UserPaused, h.Machine.PauseReason);
        h.Session.Lock();
        h.Session.Unlock();
        Assert.Equal(AppLifecycleState.Paused, h.Machine.State);
    }

    [Fact]
    public void Tutorial_SnapshotsAndRestoresPriorStateAndSettings_AndRunsPreviewNudge()
    {
        UserSettings initial = UserSettings.Default with { IntervalPreset = IntervalPreset.Every4Minutes };
        using TestHarness h = new(initial);

        h.Machine.RequestStart();
        h.Machine.EnterTutorial();

        Assert.Equal(AppLifecycleState.Tutorial, h.Machine.State);
        Assert.False(h.Power.IsAcquired);

        // Attempt to mutate settings during tutorial is ignored.
        h.Machine.UpdateSettings(initial with { IntervalPreset = IntervalPreset.Every1Minute });
        Assert.Equal(IntervalPreset.Every4Minutes, h.Machine.Settings.IntervalPreset);

        Assert.True(h.Machine.RunTutorialPreviewNudge());
        h.AdvanceBoth(TimeSpan.FromMilliseconds(300));
        Assert.Equal(4, h.Input.Moves.Count);
        Assert.Equal(0, h.Input.Moves.Sum(m => m.Dx));

        h.Machine.ExitTutorial();
        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.True(h.Power.IsAcquired);
        Assert.Equal(IntervalPreset.Every4Minutes, h.Machine.Settings.IntervalPreset);
    }

    [Fact]
    public void UipiInputFailure_DoesNotCrash_AndKeepsSleepAssertionActive()
    {
        UserSettings settings = UserSettings.Default with { IntervalPreset = IntervalPreset.Every1Minute };
        using TestHarness h = new(settings, 45, 0, 50, 45);
        h.Input.ShouldSucceed = false;

        h.Machine.RequestStart();
        h.AdvanceBoth(TimeSpan.FromSeconds(46));

        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.True(h.Power.IsAcquired);
        Assert.Empty(h.Input.Moves);
    }

    [Fact]
    public void PowerAssertionFailure_EmitsPlainEnglishWarningWithoutThrowing()
    {
        using TestHarness h = new();
        h.Power.ShouldSucceed = false;

        h.Machine.RequestStart();

        Assert.Equal(AppLifecycleState.Active, h.Machine.State);
        Assert.False(h.Machine.IsPowerAssertionHeld);
        Assert.Contains(
            h.Notices,
            n => n.Severity == NoticeSeverity.Warning && n.Message == MouseMoverStateMachine.PowerAssertionFailedNotice);
    }

    [Fact]
    public void Dispose_ReleasesPowerAssertionAndCancelsPendingTimers()
    {
        TestHarness h = new();
        h.Machine.RequestStart();
        Assert.True(h.Power.IsAcquired);

        h.Machine.Dispose();

        Assert.False(h.Power.IsAcquired);
        Assert.Equal(AppLifecycleState.Idle, h.Machine.State);
    }
}
