using MouseMover.Core.Abstractions;

namespace MouseMover.Platform.Windows.Timing;

/// <summary>Production <see cref="IClock"/> backed by <see cref="System.Threading.Timer"/>.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        TimeSpan safeDelay = delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
        return new OneShotTimer(safeDelay, callback);
    }

    private sealed class OneShotTimer : IDisposable
    {
        private readonly Action _callback;
        private readonly Timer _timer;
        private int _completed;

        public OneShotTimer(TimeSpan delay, Action callback)
        {
            _callback = callback;
            _timer = new Timer(OnElapsed, state: null, dueTime: delay, period: Timeout.InfiniteTimeSpan);
        }

        private void OnElapsed(object? state)
        {
            if (Interlocked.Exchange(ref _completed, 1) != 0)
            {
                return;
            }

            _timer.Dispose();
            _callback();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _completed, 1) != 0)
            {
                return;
            }

            _timer.Dispose();
        }
    }
}
