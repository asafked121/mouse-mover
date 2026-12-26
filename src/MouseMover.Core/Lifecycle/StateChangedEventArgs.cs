namespace MouseMover.Core.Lifecycle;

public sealed class StateChangedEventArgs(
    AppLifecycleState previousState,
    AppLifecycleState newState,
    PauseReason pauseReason) : EventArgs
{
    public AppLifecycleState PreviousState { get; } = previousState;
    public AppLifecycleState NewState { get; } = newState;
    public PauseReason PauseReason { get; } = pauseReason;
}
