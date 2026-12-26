using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Tests.Fakes;

public sealed class FakeRandomProvider(params int[] values) : IRandomProvider
{
    private readonly int[] _values = values.Length > 0 ? values : [0];
    private int _index;

    public int Next(int minInclusive, int maxExclusive)
    {
        int raw = _values[_index % _values.Length];
        _index++;
        if (raw < minInclusive)
        {
            return minInclusive;
        }

        if (raw >= maxExclusive)
        {
            return maxExclusive - 1;
        }

        return raw;
    }
}
