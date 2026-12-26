namespace MouseMover.Core.Abstractions;

/// <summary>Deterministic random-number abstraction for testing jitter bounds and alternating axes.</summary>
public interface IRandomProvider
{
    int Next(int minInclusive, int maxExclusive);
}
