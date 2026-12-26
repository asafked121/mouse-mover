namespace MouseMover.Core.Abstractions;

/// <summary>Reports Windows session lock and unlock notifications (e.g., Win+L).</summary>
public interface ISessionStateMonitor
{
    bool IsSessionLocked { get; }
    event EventHandler? SessionLocked;
    event EventHandler? SessionUnlocked;
}
