using MouseMover.Core.Lifecycle;
using Xunit;

namespace MouseMover.Core.Tests;

public sealed class IdleTickMathTests
{
    [Fact]
    public void ElapsedMilliseconds_NormalDelta_ReturnsDifference()
    {
        uint elapsed = IdleTickMath.ElapsedMilliseconds(currentTick: 25_000, lastInputTick: 10_000);
        Assert.Equal(15_000u, elapsed);
    }

    [Fact]
    public void ElapsedMilliseconds_IdenticalTicks_ReturnsZero()
    {
        uint elapsed = IdleTickMath.ElapsedMilliseconds(currentTick: 42, lastInputTick: 42);
        Assert.Equal(0u, elapsed);
    }

    [Fact]
    public void ElapsedMilliseconds_WrapsAroundUInt32Max_ReturnsAccurateDelta()
    {
        uint lastInput = uint.MaxValue - 4_999u; // 5,000 ms before rollover
        uint current = 10_000u;                   // 10,000 ms after rollover
        uint elapsed = IdleTickMath.ElapsedMilliseconds(current, lastInput);
        Assert.Equal(15_000u, elapsed);
        Assert.Equal(TimeSpan.FromSeconds(15), IdleTickMath.Elapsed(current, lastInput));
    }
}
