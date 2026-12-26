namespace MouseMover.Core.Lifecycle;

/// <summary>
/// Unsigned 32-bit tick math matching Windows GetTickCount / GetLastInputInfo (~49.7-day wraparound).
/// </summary>
public static class IdleTickMath
{
    public static uint ElapsedMilliseconds(uint currentTick, uint lastInputTick)
        => unchecked(currentTick - lastInputTick);

    public static TimeSpan Elapsed(uint currentTick, uint lastInputTick)
        => TimeSpan.FromMilliseconds(ElapsedMilliseconds(currentTick, lastInputTick));
}
