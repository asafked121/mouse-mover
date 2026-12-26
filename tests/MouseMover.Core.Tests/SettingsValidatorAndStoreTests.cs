using MouseMover.Core.Settings;
using Xunit;

namespace MouseMover.Core.Tests;

public sealed class SettingsValidatorAndStoreTests : IDisposable
{
    private readonly string _tempDir;

    public SettingsValidatorAndStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"MouseMoverTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void SerializeAndDeserialize_ValidSettings_RoundTripsCleanly()
    {
        UserSettings input = new(
            SchemaVersion: 1,
            IntervalPreset: IntervalPreset.Every4Minutes,
            AutoStopPreset: AutoStopPreset.TwoHours,
            StartWithWindows: true,
            HasSeenCloseToTrayTip: true,
            HasSeenFirstLaunchTutorial: true);

        string json = SettingsValidator.Serialize(input);
        SettingsLoadResult result = SettingsValidator.DeserializeAndValidate(json);

        Assert.False(result.RecoveredToDefaults);
        Assert.Null(result.NoticeMessage);
        Assert.Equal(input, result.Settings);
    }

    [Fact]
    public void Deserialize_MalformedJson_ReturnsDefaultsWithPlainEnglishNotice()
    {
        SettingsLoadResult result = SettingsValidator.DeserializeAndValidate("{ not valid json");

        Assert.True(result.RecoveredToDefaults);
        Assert.Equal(UserSettings.Default, result.Settings);
        Assert.Equal(SettingsValidator.CorruptRecoveryNotice, result.NoticeMessage);
    }

    [Fact]
    public void Deserialize_UnknownEnumAndSchemaVersion_ClampsToSafeDefaults()
    {
        const string json = """
            {
              "schemaVersion": 99,
              "intervalPreset": "Every99Minutes",
              "autoStopPreset": "ForeverAndEver",
              "startWithWindows": true,
              "hasSeenCloseToTrayTip": true,
              "hasSeenFirstLaunchTutorial": false
            }
            """;

        SettingsLoadResult result = SettingsValidator.DeserializeAndValidate(json);

        Assert.True(result.RecoveredToDefaults);
        Assert.Equal(UserSettings.CurrentSchemaVersion, result.Settings.SchemaVersion);
        Assert.Equal(IntervalPreset.Every3Minutes, result.Settings.IntervalPreset);
        Assert.Equal(AutoStopPreset.Never, result.Settings.AutoStopPreset);
        Assert.True(result.Settings.StartWithWindows);
        Assert.True(result.Settings.HasSeenCloseToTrayTip);
        Assert.Equal(SettingsValidator.CorruptRecoveryNotice, result.NoticeMessage);
    }

    [Fact]
    public void AtomicFileSettingsStore_MissingFile_ReturnsDefaultsWithoutNotice()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        AtomicFileSettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.False(result.RecoveredToDefaults);
        Assert.Null(result.NoticeMessage);
        Assert.Equal(UserSettings.Default, result.Settings);
    }

    [Fact]
    public void AtomicFileSettingsStore_SaveAndReload_LeavesNoTempFiles()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        AtomicFileSettingsStore store = new(path);
        UserSettings expected = UserSettings.Default with
        {
            IntervalPreset = IntervalPreset.Every1Minute,
            AutoStopPreset = AutoStopPreset.FourHours,
            HasSeenCloseToTrayTip = true,
        };

        SettingsSaveResult saveResult = store.Save(expected);
        Assert.True(saveResult.Succeeded);
        Assert.Null(saveResult.NoticeMessage);

        string[] tmpFiles = Directory.GetFiles(_tempDir, "*.tmp");
        Assert.Empty(tmpFiles);

        SettingsLoadResult loadResult = store.Load();
        Assert.False(loadResult.RecoveredToDefaults);
        Assert.Equal(expected, loadResult.Settings);
    }

    [Fact]
    public void AtomicFileSettingsStore_CorruptedFileOnDisk_RecoversSafely()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, "corrupted!!!");
        AtomicFileSettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.True(result.RecoveredToDefaults);
        Assert.Equal(UserSettings.Default, result.Settings);
        Assert.Equal(SettingsValidator.CorruptRecoveryNotice, result.NoticeMessage);
    }

    [Fact]
    public void AtomicFileSettingsStore_UnwritableTarget_ReturnsPlainEnglishFailure()
    {
        // Create a file where the parent directory path should be so CreateDirectory fails cleanly.
        string blockingFile = Path.Combine(_tempDir, "not-a-directory");
        File.WriteAllText(blockingFile, "block");
        string invalidTarget = Path.Combine(blockingFile, "settings.json");
        AtomicFileSettingsStore store = new(invalidTarget);

        SettingsSaveResult result = store.Save(UserSettings.Default);

        Assert.False(result.Succeeded);
        Assert.Equal(AtomicFileSettingsStore.SaveFailedNotice, result.NoticeMessage);
    }
}
