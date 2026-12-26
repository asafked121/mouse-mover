using System.Text;

namespace MouseMover.Platform.Windows.Logging;

/// <summary>
/// Privacy-safe, size-capped rolling log writer under %LOCALAPPDATA%\MouseMover\logs\.
/// Max 2 files x 512 KB (1 MB total). Records lifecycle events and sanitized error categories
/// only—never keystrokes, cursor coordinates over time, window titles, filenames, or user content.
/// </summary>
public sealed class RollingFileLogger
{
    public const long MaxFileBytes = 512 * 1024;

    private readonly string _logFilePath;
    private readonly string _backupFilePath;
    private readonly string _logsDirectory;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly object _sync = new();

    public RollingFileLogger(string logFilePath, Func<DateTimeOffset>? utcNow = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logFilePath);
        _logFilePath = Path.GetFullPath(logFilePath);
        _backupFilePath = $"{_logFilePath}.1";
        _logsDirectory = Path.GetDirectoryName(_logFilePath)
            ?? throw new ArgumentException("Log path must include a parent directory.", nameof(logFilePath));
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public void LogInfo(string eventName) => WriteLine("INFO", eventName);

    public void LogWarning(string eventName) => WriteLine("WARN", eventName);

    private void WriteLine(string level, string eventName)
    {
        if (string.IsNullOrWhiteSpace(eventName))
        {
            return;
        }

        string sanitized = eventName.Replace('\r', ' ').Replace('\n', ' ').Trim();
        string line = $"{_utcNow():O} [{level}] {sanitized}{Environment.NewLine}";
        byte[] bytes = Encoding.UTF8.GetBytes(line);

        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(_logsDirectory);
                RotateIfNeeded(bytes.Length);

                using FileStream stream = new(
                    _logFilePath,
                    FileMode.Append,
                    FileAccess.Write,
                    FileShare.Read);
                stream.Write(bytes, 0, bytes.Length);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // Logging must never crash or block the user experience.
            }
        }
    }

    private void RotateIfNeeded(int incomingBytes)
    {
        if (!File.Exists(_logFilePath))
        {
            return;
        }

        FileInfo info = new(_logFilePath);
        if (info.Length + incomingBytes <= MaxFileBytes)
        {
            return;
        }

        File.Move(_logFilePath, _backupFilePath, overwrite: true);
    }
}
