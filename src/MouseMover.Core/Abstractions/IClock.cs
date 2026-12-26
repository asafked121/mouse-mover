namespace MouseMover.Core.Abstractions;

/// <summary>Deterministic time and one-shot timer abstraction for Core tests.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
    IDisposable Schedule(TimeSpan delay, Action callback);
}
