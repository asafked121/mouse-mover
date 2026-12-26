using MouseMover.Core.Abstractions;
using MouseMover.Core.Settings;

namespace MouseMover.Core.Scheduling;

/// <summary>Gate A-approved timing bounds, jitter ranges, and self-input disambiguation guards.</summary>
public static class NudgeTimingPolicy
{
    public static readonly TimeSpan YieldGracePeriod = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan AbsorptionGuard = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan IdlePollInterval = TimeSpan.FromSeconds(1);

    public const int NormalLegMinDelayMs = 40;
    public const int NormalLegMaxDelayMs = 80;

    public static (TimeSpan Min, TimeSpan Max) GetJitterRange(IntervalPreset preset) => preset switch
    {
        IntervalPreset.Every1Minute => (TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(75)),
        IntervalPreset.Every3Minutes => (TimeSpan.FromSeconds(140), TimeSpan.FromSeconds(210)),
        IntervalPreset.Every4Minutes => (TimeSpan.FromSeconds(200), TimeSpan.FromSeconds(255)),
        _ => (TimeSpan.FromSeconds(140), TimeSpan.FromSeconds(210)),
    };

    public static TimeSpan? GetAutoStopDuration(AutoStopPreset preset) => preset switch
    {
        AutoStopPreset.Never => null,
        AutoStopPreset.OneHour => TimeSpan.FromHours(1),
        AutoStopPreset.TwoHours => TimeSpan.FromHours(2),
        AutoStopPreset.FourHours => TimeSpan.FromHours(4),
        _ => null,
    };

    public static TimeSpan NextNudgeDelay(IntervalPreset preset, IRandomProvider random)
    {
        ArgumentNullException.ThrowIfNull(random);
        (TimeSpan min, TimeSpan max) = GetJitterRange(preset);
        int minSeconds = (int)min.TotalSeconds;
        int maxSecondsInclusive = (int)max.TotalSeconds;
        int chosenSeconds = random.Next(minSeconds, maxSecondsInclusive + 1);
        int clampedSeconds = Math.Clamp(chosenSeconds, minSeconds, maxSecondsInclusive);
        return TimeSpan.FromSeconds(clampedSeconds);
    }
}
