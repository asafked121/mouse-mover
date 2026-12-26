namespace MouseMover.Core.Lifecycle;

/// <summary>Explicit finite lifecycle states for Mouse Mover (no ad-hoc boolean flags).</summary>
public enum AppLifecycleState
{
    Idle,
    Active,
    YieldingToUser,
    Paused,
    Tutorial,
}
