using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Tests.Fakes;

public sealed class FakePowerAssertion : IPowerAssertion
{
    public bool ShouldSucceed { get; set; } = true;
    public bool IsAcquired { get; private set; }
    public int AcquireCount { get; private set; }
    public int ReleaseCount { get; private set; }

    public bool AcquireKeepAwake()
    {
        AcquireCount++;
        if (!ShouldSucceed)
        {
            IsAcquired = false;
            return false;
        }

        IsAcquired = true;
        return true;
    }

    public void Release()
    {
        ReleaseCount++;
        IsAcquired = false;
    }

    public void Dispose() => Release();
}
