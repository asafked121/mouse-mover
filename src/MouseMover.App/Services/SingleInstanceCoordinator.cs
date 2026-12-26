namespace MouseMover.App.Services;

/// <summary>
/// Per-user single-instance activation using a named Mutex and EventWaitHandle.
/// Zero network sockets or elevated privileges required.
/// </summary>
public sealed class SingleInstanceCoordinator : IDisposable
{
    private const string MutexName = @"Local\MouseMover_SingleInstance";
    private const string ActivateEventName = @"Local\MouseMover_ActivateEvent";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activateEvent;
    private readonly EventWaitHandle _shutdownEvent;
    private readonly Thread? _listenerThread;
    private bool _disposed;

    public SingleInstanceCoordinator()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        IsPrimaryInstance = createdNew;
        _activateEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, ActivateEventName);
        _shutdownEvent = new EventWaitHandle(initialState: false, EventResetMode.ManualReset);

        if (IsPrimaryInstance)
        {
            _listenerThread = new Thread(ListenForActivation)
            {
                IsBackground = true,
                Name = "MouseMover.SingleInstanceListener",
            };
            _listenerThread.Start();
        }
    }

    public bool IsPrimaryInstance { get; }

    public event EventHandler? ActivationRequested;

    public void SignalPrimaryInstance()
    {
        try
        {
            _activateEvent.Set();
        }
        catch (ObjectDisposedException)
        {
            // App is shutting down.
        }
    }

    private void ListenForActivation()
    {
        WaitHandle[] handles = [_shutdownEvent, _activateEvent];
        while (true)
        {
            int signaled = WaitHandle.WaitAny(handles);
            if (signaled == 0)
            {
                return;
            }

            ActivationRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdownEvent.Set();
        _listenerThread?.Join(TimeSpan.FromMilliseconds(500));

        if (IsPrimaryInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Already released.
            }
        }

        _activateEvent.Dispose();
        _shutdownEvent.Dispose();
        _mutex.Dispose();
    }
}
