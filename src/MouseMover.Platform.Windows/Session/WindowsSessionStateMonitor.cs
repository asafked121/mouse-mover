using Microsoft.Win32;
using MouseMover.Core.Abstractions;

namespace MouseMover.Platform.Windows.Session;

/// <summary>Monitors Windows session lock/unlock events (e.g., Win+L) via SystemEvents.SessionSwitch.</summary>
public sealed class WindowsSessionStateMonitor : ISessionStateMonitor, IDisposable
{
    private int _isLocked;
    private bool _disposed;

    public WindowsSessionStateMonitor()
    {
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public bool IsSessionLocked => Volatile.Read(ref _isLocked) == 1;

    public event EventHandler? SessionLocked;
    public event EventHandler? SessionUnlocked;

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
        {
            Volatile.Write(ref _isLocked, 1);
            SessionLocked?.Invoke(this, EventArgs.Empty);
        }
        else if (e.Reason == SessionSwitchReason.SessionUnlock)
        {
            Volatile.Write(ref _isLocked, 0);
            SessionUnlocked?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
    }
}
