using System.Text;
using MouseMover.Core.Abstractions;

namespace MouseMover.Core.Settings;

/// <summary>
/// Persists validated settings atomically via a random-named sibling temp file in the same directory
/// (never shared %TEMP%). Returns plain-English notices on any I/O failure.
/// </summary>
public sealed class AtomicFileSettingsStore : ISettingsStore
{
    public const string SaveFailedNotice =
        "We couldn't save your settings right now, so your changes will apply for this session.";

    private readonly string _filePath;
    private readonly string _directoryPath;

    public AtomicFileSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
        _directoryPath = Path.GetDirectoryName(_filePath)
            ?? throw new ArgumentException("Settings path must include a parent directory.", nameof(filePath));
    }

    public string FilePath => _filePath;

    public SettingsLoadResult Load()
    {
        if (!File.Exists(_filePath))
        {
            return new SettingsLoadResult(UserSettings.Default, RecoveredToDefaults: false, NoticeMessage: null);
        }

        try
        {
            string json = File.ReadAllText(_filePath, Encoding.UTF8);
            return SettingsValidator.DeserializeAndValidate(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new SettingsLoadResult(
                UserSettings.Default,
                RecoveredToDefaults: true,
                NoticeMessage: SettingsValidator.CorruptRecoveryNotice);
        }
    }

    public SettingsSaveResult Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string json = SettingsValidator.Serialize(settings);
        string tempPath = Path.Combine(_directoryPath, $"{Path.GetFileName(_filePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            Directory.CreateDirectory(_directoryPath);

            using (FileStream stream = new(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                options: FileOptions.WriteThrough))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, _filePath, overwrite: true);
            return new SettingsSaveResult(Succeeded: true, NoticeMessage: null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            TryDeleteTempFile(tempPath);
            return new SettingsSaveResult(Succeeded: false, NoticeMessage: SaveFailedNotice);
        }
    }

    private static void TryDeleteTempFile(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup only.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup only.
        }
    }
}
