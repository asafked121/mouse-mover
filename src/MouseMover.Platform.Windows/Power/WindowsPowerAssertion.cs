using MouseMover.Core.Abstractions;
using MouseMover.Platform.Windows.Native;

namespace MouseMover.Platform.Windows.Power;

/// <summary>Requests or releases display/system sleep prevention via Win32 SetThreadExecutionState.</summary>
public sealed class WindowsPowerAssertion : IPowerAssertion
{
    private const NativeMethods.ExecutionState KeepAwakeFlags =
        NativeMethods.ExecutionState.Continuous
        | NativeMethods.ExecutionState.DisplayRequired
        | NativeMethods.ExecutionState.SystemRequired;

    public bool AcquireKeepAwake()
    {
        NativeMethods.ExecutionState previous = NativeMethods.SetThreadExecutionState(KeepAwakeFlags);
        return previous != 0;
    }

    public void Release()
    {
        _ = NativeMethods.SetThreadExecutionState(NativeMethods.ExecutionState.Continuous);
    }

    public void Dispose() => Release();
}
