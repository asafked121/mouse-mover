using System.Text.Json;
using System.Text.Json.Serialization;

namespace MouseMover.Core.Settings;

/// <summary>Strict, non-polymorphic System.Text.Json serializer and validator/clamper for UserSettings.</summary>
public static class SettingsValidator
{
    public const string CorruptRecoveryNotice =
        "Your saved settings couldn't be read, so we reset them to safe defaults.";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private sealed class UserSettingsDto
    {
        public int? SchemaVersion { get; set; }
        public string? IntervalPreset { get; set; }
        public string? AutoStopPreset { get; set; }
        public bool? StartWithWindows { get; set; }
        public bool? HasSeenCloseToTrayTip { get; set; }
        public bool? HasSeenFirstLaunchTutorial { get; set; }
    }

    public static string Serialize(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        UserSettings clamped = Clamp(settings);
        UserSettingsDto dto = new()
        {
            SchemaVersion = UserSettings.CurrentSchemaVersion,
            IntervalPreset = clamped.IntervalPreset.ToString(),
            AutoStopPreset = clamped.AutoStopPreset.ToString(),
            StartWithWindows = clamped.StartWithWindows,
            HasSeenCloseToTrayTip = clamped.HasSeenCloseToTrayTip,
            HasSeenFirstLaunchTutorial = clamped.HasSeenFirstLaunchTutorial,
        };
        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    public static SettingsLoadResult DeserializeAndValidate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SettingsLoadResult(UserSettings.Default, RecoveredToDefaults: true, CorruptRecoveryNotice);
        }

        UserSettingsDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<UserSettingsDto>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return new SettingsLoadResult(UserSettings.Default, RecoveredToDefaults: true, CorruptRecoveryNotice);
        }

        if (dto is null)
        {
            return new SettingsLoadResult(UserSettings.Default, RecoveredToDefaults: true, CorruptRecoveryNotice);
        }

        bool hadInvalidValue = false;

        if (dto.SchemaVersion is not UserSettings.CurrentSchemaVersion)
        {
            hadInvalidValue = true;
        }

        IntervalPreset interval = UserSettings.Default.IntervalPreset;
        if (dto.IntervalPreset is null || !TryParseIntervalPreset(dto.IntervalPreset, out interval))
        {
            interval = UserSettings.Default.IntervalPreset;
            hadInvalidValue = true;
        }

        AutoStopPreset autoStop = UserSettings.Default.AutoStopPreset;
        if (dto.AutoStopPreset is null || !TryParseAutoStopPreset(dto.AutoStopPreset, out autoStop))
        {
            autoStop = UserSettings.Default.AutoStopPreset;
            hadInvalidValue = true;
        }

        UserSettings validated = new(
            SchemaVersion: UserSettings.CurrentSchemaVersion,
            IntervalPreset: interval,
            AutoStopPreset: autoStop,
            StartWithWindows: dto.StartWithWindows ?? false,
            HasSeenCloseToTrayTip: dto.HasSeenCloseToTrayTip ?? false,
            HasSeenFirstLaunchTutorial: dto.HasSeenFirstLaunchTutorial ?? false);

        return new SettingsLoadResult(
            Settings: validated,
            RecoveredToDefaults: hadInvalidValue,
            NoticeMessage: hadInvalidValue ? CorruptRecoveryNotice : null);
    }

    public static UserSettings Clamp(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        IntervalPreset interval = Enum.IsDefined(settings.IntervalPreset)
            ? settings.IntervalPreset
            : UserSettings.Default.IntervalPreset;

        AutoStopPreset autoStop = Enum.IsDefined(settings.AutoStopPreset)
            ? settings.AutoStopPreset
            : UserSettings.Default.AutoStopPreset;

        return settings with
        {
            SchemaVersion = UserSettings.CurrentSchemaVersion,
            IntervalPreset = interval,
            AutoStopPreset = autoStop,
        };
    }

    private static bool TryParseIntervalPreset(string value, out IntervalPreset result)
    {
        if (Enum.TryParse(value, ignoreCase: false, out IntervalPreset parsed) && Enum.IsDefined(parsed))
        {
            result = parsed;
            return true;
        }

        result = UserSettings.Default.IntervalPreset;
        return false;
    }

    private static bool TryParseAutoStopPreset(string value, out AutoStopPreset result)
    {
        if (Enum.TryParse(value, ignoreCase: false, out AutoStopPreset parsed) && Enum.IsDefined(parsed))
        {
            result = parsed;
            return true;
        }

        result = UserSettings.Default.AutoStopPreset;
        return false;
    }
}
