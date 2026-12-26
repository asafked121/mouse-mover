namespace MouseMover.Core.Lifecycle;

/// <summary>Metadata clarifying why the state machine is in <see cref="AppLifecycleState.Paused"/>.</summary>
public enum PauseReason
{
    None,
    UserPaused,
    SessionLock,
}
