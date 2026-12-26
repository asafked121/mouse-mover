using MouseMover.Core.Settings;

namespace MouseMover.Core.Abstractions;

/// <summary>Loads and atomically persists validated UserSettings under %LOCALAPPDATA%\MouseMover\.</summary>
public interface ISettingsStore
{
    SettingsLoadResult Load();
    SettingsSaveResult Save(UserSettings settings);
}
