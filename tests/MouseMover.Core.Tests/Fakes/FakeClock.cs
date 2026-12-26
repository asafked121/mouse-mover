using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Tests.Fakes;

public sealed class FakeClock : IClock
{
    private readonly List<ScheduledItem> _items = [];
    private long _nextSequence;

    public FakeClock(DateTimeOffset? startUtc = null)
    {
        UtcNow = startUtc ?? new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    }

    public DateTimeOffset UtcNow { get; private set; }

    public int PendingCount => _items.Count(i => !i.Cancelled);

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        TimeSpan safeDelay = delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
        ScheduledItem item = new(UtcNow + safeDelay, _nextSequence++, callback);
        _items.Add(item);
        return new Cancellation(item);
    }

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Cannot move clock backward.");
        }

        DateTimeOffset target = UtcNow + duration;

        while (true)
        {
            ScheduledItem? next = _items
                .Where(i => !i.Cancelled && i.DueAtUtc <= target)
                .OrderBy(i => i.DueAtUtc)
                .ThenBy(i => i.Sequence)
                .FirstOrDefault();

            if (next is null)
            {
                break;
            }

            _items.Remove(next);
            UtcNow = next.DueAtUtc;
            next.Callback();
        }

        UtcNow = target;
    }

    private sealed class ScheduledItem(DateTimeOffset dueAtUtc, long sequence, Action callback)
    {
        public DateTimeOffset DueAtUtc { get; } = dueAtUtc;
        public long Sequence { get; } = sequence;
        public Action Callback { get; } = callback;
        public bool Cancelled { get; set; }
    }

    private sealed class Cancellation(ScheduledItem item) : IDisposable
    {
        public void Dispose() => item.Cancelled = true;
    }
}
