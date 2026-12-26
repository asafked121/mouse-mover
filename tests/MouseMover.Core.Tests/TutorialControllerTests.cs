using MouseMover.Core.Lifecycle;
using MouseMover.Core.Settings;
using MouseMover.Core.Tutorial;
using Xunit;

namespace MouseMover.Core.Tests;

public sealed class TutorialControllerTests
{
    [Fact]
    public void StartAndNavigate_CoversAllFiveStepsWithBackNextAndCompletion()
    {
        UserSettings saved = UserSettings.Default with { IntervalPreset = IntervalPreset.Every4Minutes };
        TutorialController controller = new();

        controller.Start(saved, AppLifecycleState.Active);

        Assert.True(controller.IsActive);
        Assert.Equal(5, controller.Steps.Count);
        Assert.Equal(1, controller.CurrentStep.StepNumber);
        Assert.True(controller.CurrentStep.IsInteractive);
        Assert.False(controller.CanGoBack);
        Assert.True(controller.CanGoNext);

        controller.MarkInteractiveStepCompleted();
        Assert.True(controller.InteractiveStepCompleted);

        Assert.True(controller.Next());
        Assert.Equal(2, controller.CurrentStep.StepNumber);
        Assert.True(controller.CanGoBack);

        Assert.True(controller.Back());
        Assert.Equal(1, controller.CurrentStep.StepNumber);

        Assert.True(controller.Next()); // 2
        Assert.True(controller.Next()); // 3
        Assert.True(controller.Next()); // 4
        Assert.True(controller.Next()); // 5
        Assert.True(controller.IsLastStep);

        Assert.False(controller.Next()); // Completes on step 5
        Assert.False(controller.IsActive);
    }

    [Fact]
    public void SkipAndReplay_PreservesSettingsSnapshotWithoutMutation()
    {
        UserSettings original = UserSettings.Default with
        {
            IntervalPreset = IntervalPreset.Every1Minute,
            AutoStopPreset = AutoStopPreset.TwoHours,
            StartWithWindows = true,
            HasSeenCloseToTrayTip = true,
        };
        TutorialController controller = new();

        controller.Start(original, AppLifecycleState.Paused);
        Assert.True(controller.Next());
        UserSettings? restoredOnSkip = controller.Skip();

        Assert.False(controller.IsActive);
        Assert.Equal(original, restoredOnSkip);

        controller.Replay(original, AppLifecycleState.Idle);
        Assert.True(controller.IsActive);
        Assert.Equal(1, controller.CurrentStep.StepNumber);
        Assert.False(controller.InteractiveStepCompleted);
        Assert.Equal(original, controller.SettingsSnapshot);
    }
}
