using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Tests.Fakes;

public sealed class FakeInputSimulator(FakeIdleTimeProvider idleTime) : IInputSimulator
{
    private readonly List<(int Dx, int Dy)> _moves = [];

    public IReadOnlyList<(int Dx, int Dy)> Moves => _moves;
    public bool ShouldSucceed { get; set; } = true;

    public bool MoveRelative(int dx, int dy)
    {
        if (!ShouldSucceed)
        {
            return false;
        }

        _moves.Add((dx, dy));
        // Mirror real Windows SendInput updating GetLastInputInfo().dwTime.
        idleTime.LastInputTick = idleTime.CurrentTick;
        return true;
    }

    public void Clear() => _moves.Clear();
}
