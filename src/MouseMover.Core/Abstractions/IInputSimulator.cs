namespace MouseMover.Core.Abstractions;

/// <summary>Issues tiny relative cursor moves (Win32: SendInput MOUSEEVENTF_MOVE only).</summary>
public interface IInputSimulator
{
    bool MoveRelative(int dx, int dy);
}
