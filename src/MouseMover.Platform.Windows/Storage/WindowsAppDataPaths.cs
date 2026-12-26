namespace MouseMover.Platform.Windows.Storage;

/// <summary>Canonical per-user storage paths strictly under %LOCALAPPDATA%\MouseMover\.</summary>
public static class WindowsAppDataPaths
{
    public const string AppFolderName = "MouseMover";
    public const string SettingsFileName = "settings.json";
    public const string LogsFolderName = "logs";
    public const string LogFileName = "mousemover.log";
    public const string UpdatesFolderName = "updates";

    public static string AppDirectory
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppFolderName);

    public static string SettingsFilePath
        => Path.Combine(AppDirectory, SettingsFileName);

    public static string LogsDirectory
        => Path.Combine(AppDirectory, LogsFolderName);

    public static string LogFilePath
        => Path.Combine(LogsDirectory, LogFileName);

    public static string UpdatesDirectory
        => Path.Combine(AppDirectory, UpdatesFolderName);
}
