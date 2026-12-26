using MouseMover.Core.Abstractions;

namespace MouseMover.Platform.Windows.Timing;

/// <summary>Production <see cref="IRandomProvider"/> backed by <see cref="Random.Shared"/>.</summary>
public sealed class SystemRandomProvider : IRandomProvider
{
    public int Next(int minInclusive, int maxExclusive) => Random.Shared.Next(minInclusive, maxExclusive);
}
