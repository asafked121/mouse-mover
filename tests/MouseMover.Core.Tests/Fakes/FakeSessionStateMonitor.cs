using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Tests.Fakes;

public sealed class FakeSessionStateMonitor : ISessionStateMonitor
{
    public bool IsSessionLocked { get; private set; }
    public event EventHandler? SessionLocked;
    public event EventHandler? SessionUnlocked;

    public void Lock()
    {
        IsSessionLocked = true;
        SessionLocked?.Invoke(this, EventArgs.Empty);
    }

    public void Unlock()
    {
        IsSessionLocked = false;
        SessionUnlocked?.Invoke(this, EventArgs.Empty);
    }
}
