using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Scheduling;

/// <summary>
/// Generates balanced, net-zero relative micro-movement sequences so the cursor always
/// returns to its exact resting pixel with zero drift.
/// </summary>
public sealed class MotionPatternGenerator
{
    private bool _nextAxisHorizontal = true;

    public IReadOnlyList<MotionStep> CreateNormalNudge(IRandomProvider random)
    {
        ArgumentNullException.ThrowIfNull(random);

        int sign = random.Next(0, 2) == 0 ? 1 : -1;
        int delayMs = Math.Clamp(
            random.Next(NudgeTimingPolicy.NormalLegMinDelayMs, NudgeTimingPolicy.NormalLegMaxDelayMs + 1),
            NudgeTimingPolicy.NormalLegMinDelayMs,
            NudgeTimingPolicy.NormalLegMaxDelayMs);

        bool horizontal = _nextAxisHorizontal;
        _nextAxisHorizontal = !_nextAxisHorizontal;

        int dx = horizontal ? sign : 0;
        int dy = horizontal ? 0 : sign;

        return
        [
            new MotionStep(dx, dy, TimeSpan.FromMilliseconds(delayMs)),
            new MotionStep(-dx, -dy, TimeSpan.Zero),
        ];
    }

    /// <summary>
    /// Gentle visible ~5 px round-trip used strictly during the interactive Tutorial hands-on step.
    /// </summary>
    public static IReadOnlyList<MotionStep> CreateTutorialPreviewNudge() =>
    [
        new MotionStep(2, 0, TimeSpan.FromMilliseconds(60)),
        new MotionStep(3, 0, TimeSpan.FromMilliseconds(70)),
        new MotionStep(-3, 0, TimeSpan.FromMilliseconds(60)),
        new MotionStep(-2, 0, TimeSpan.Zero),
    ];
}
