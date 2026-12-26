namespace MouseMover.Core.Abstractions;

/// <summary>Acquires and releases display and system sleep prevention (Win32: SetThreadExecutionState).</summary>
public interface IPowerAssertion : IDisposable
{
    bool AcquireKeepAwake();
    void Release();
}
