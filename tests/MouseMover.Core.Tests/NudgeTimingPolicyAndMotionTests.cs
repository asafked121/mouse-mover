using MouseMover.Core.Scheduling;
using MouseMover.Core.Settings;
using MouseMover.Core.Tests.Fakes;
using Xunit;

namespace MouseMover.Core.Tests;

public sealed class NudgeTimingPolicyAndMotionTests
{
    [Theory]
    [InlineData(IntervalPreset.Every1Minute, 45, 75)]
    [InlineData(IntervalPreset.Every3Minutes, 140, 210)]
    [InlineData(IntervalPreset.Every4Minutes, 200, 255)]
    public void JitterRanges_AreStrictlyBelowTeamsFiveMinuteThreshold(
        IntervalPreset preset,
        int expectedMinSec,
        int expectedMaxSec)
    {
        (TimeSpan min, TimeSpan max) = NudgeTimingPolicy.GetJitterRange(preset);

        Assert.Equal(expectedMinSec, (int)min.TotalSeconds);
        Assert.Equal(expectedMaxSec, (int)max.TotalSeconds);
        Assert.True(max < TimeSpan.FromMinutes(5), "Jitter max must stay safely under Teams' 5-minute Away limit.");
    }

    [Fact]
    public void NextNudgeDelay_ClampsWithinConfiguredBounds()
    {
        FakeRandomProvider low = new(0);
        FakeRandomProvider high = new(9999);

        Assert.Equal(TimeSpan.FromSeconds(45), NudgeTimingPolicy.NextNudgeDelay(IntervalPreset.Every1Minute, low));
        Assert.Equal(TimeSpan.FromSeconds(75), NudgeTimingPolicy.NextNudgeDelay(IntervalPreset.Every1Minute, high));
        Assert.Equal(TimeSpan.FromSeconds(200), NudgeTimingPolicy.NextNudgeDelay(IntervalPreset.Every4Minutes, low));
        Assert.Equal(TimeSpan.FromSeconds(255), NudgeTimingPolicy.NextNudgeDelay(IntervalPreset.Every4Minutes, high));
    }

    [Fact]
    public void AutoStopDurations_MatchApprovedPresets()
    {
        Assert.Null(NudgeTimingPolicy.GetAutoStopDuration(AutoStopPreset.Never));
        Assert.Equal(TimeSpan.FromHours(1), NudgeTimingPolicy.GetAutoStopDuration(AutoStopPreset.OneHour));
        Assert.Equal(TimeSpan.FromHours(2), NudgeTimingPolicy.GetAutoStopDuration(AutoStopPreset.TwoHours));
        Assert.Equal(TimeSpan.FromHours(4), NudgeTimingPolicy.GetAutoStopDuration(AutoStopPreset.FourHours));
    }

    [Fact]
    public void CreateNormalNudge_IsNetZero_AlternatesAxes_AndCompletesWithin100Ms()
    {
        MotionPatternGenerator generator = new();
        FakeRandomProvider random = new(0, 60, 1, 75);

        IReadOnlyList<MotionStep> first = generator.CreateNormalNudge(random);
        IReadOnlyList<MotionStep> second = generator.CreateNormalNudge(random);

        Assert.Equal(0, first.Sum(s => s.Dx));
        Assert.Equal(0, first.Sum(s => s.Dy));
        Assert.NotEqual(0, first[0].Dx);
        Assert.Equal(0, first[0].Dy);
        Assert.True(TimeSpan.FromTicks(first.Sum(s => s.DelayAfter.Ticks)) <= TimeSpan.FromMilliseconds(100));

        Assert.Equal(0, second.Sum(s => s.Dx));
        Assert.Equal(0, second.Sum(s => s.Dy));
        Assert.Equal(0, second[0].Dx);
        Assert.NotEqual(0, second[0].Dy);
        Assert.True(TimeSpan.FromTicks(second.Sum(s => s.DelayAfter.Ticks)) <= TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void CreateTutorialPreviewNudge_IsVisibleFivePixelRoundTripWithNetZeroDrift()
    {
        IReadOnlyList<MotionStep> steps = MotionPatternGenerator.CreateTutorialPreviewNudge();

        Assert.Equal(0, steps.Sum(s => s.Dx));
        Assert.Equal(0, steps.Sum(s => s.Dy));
        int maxExcursion = steps
            .Aggregate((Cur: 0, Max: 0), (acc, step) =>
            {
                int next = acc.Cur + step.Dx;
                return (next, Math.Max(acc.Max, Math.Abs(next)));
            })
            .Max;
        Assert.Equal(5, maxExcursion);
    }
}
