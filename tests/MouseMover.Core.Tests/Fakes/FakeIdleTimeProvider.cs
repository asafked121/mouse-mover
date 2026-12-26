using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Tests.Fakes;

public sealed class FakeIdleTimeProvider(uint initialTick = 100_000) : IIdleTimeProvider
{
    public uint CurrentTick { get; set; } = initialTick;
    public uint LastInputTick { get; set; } = initialTick;

    public uint GetCurrentTick() => CurrentTick;
    public uint GetLastInputTick() => LastInputTick;

    public void AdvanceMilliseconds(uint deltaMs)
    {
        CurrentTick = unchecked(CurrentTick + deltaMs);
    }

    public void SimulateUserInput()
    {
        LastInputTick = CurrentTick;
    }
}
