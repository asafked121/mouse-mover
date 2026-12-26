namespace MouseMover.Core.Settings;

public sealed record SettingsLoadResult(
    UserSettings Settings,
    bool RecoveredToDefaults,
    string? NoticeMessage);

public sealed record SettingsSaveResult(
    bool Succeeded,
    string? NoticeMessage);

public sealed record StartupChangeResult(
    bool Succeeded,
    bool IsEnabled,
    string? NoticeMessage);
