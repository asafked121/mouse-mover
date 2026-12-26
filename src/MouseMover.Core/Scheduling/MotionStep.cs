namespace MouseMover.Core.Scheduling;

/// <summary>A single relative cursor movement step followed by an optional pause.</summary>
public readonly record struct MotionStep(int Dx, int Dy, TimeSpan DelayAfter);
