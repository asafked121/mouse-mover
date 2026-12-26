namespace MouseMover.Core.Settings;

/// <summary>Immutable, validated user preferences persisted locally as JSON.</summary>
public sealed record UserSettings(
    int SchemaVersion,
    IntervalPreset IntervalPreset,
    AutoStopPreset AutoStopPreset,
    bool StartWithWindows,
    bool HasSeenCloseToTrayTip,
    bool HasSeenFirstLaunchTutorial)
{
    public const int CurrentSchemaVersion = 1;

    public static UserSettings Default { get; } = new(
        SchemaVersion: CurrentSchemaVersion,
        IntervalPreset: IntervalPreset.Every3Minutes,
        AutoStopPreset: AutoStopPreset.Never,
        StartWithWindows: false,
        HasSeenCloseToTrayTip: false,
        HasSeenFirstLaunchTutorial: false);
}
