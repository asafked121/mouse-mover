using System.Security;
using Microsoft.Win32;
using MouseMover.Core.Abstractions;
using MouseMover.Core.Settings;

namespace MouseMover.Platform.Windows.Startup;

/// <summary>
/// Manages the opt-in "Start with Windows" entry strictly under per-user
/// HKCU\Software\Microsoft\Windows\CurrentVersion\Run (never HKLM, no admin rights).
/// </summary>
public sealed class WindowsStartupManager : IStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MouseMover";

    public const string UpdateFailedNotice =
        "We couldn't update Start with Windows right now. Please try again.";

    private readonly string _executablePath;

    public WindowsStartupManager(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        _executablePath = Path.GetFullPath(executablePath);
    }

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public StartupChangeResult SetEnabled(bool enabled)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                key.SetValue(ValueName, $"\"{_executablePath}\"", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return new StartupChangeResult(Succeeded: true, IsEnabled: enabled, NoticeMessage: null);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return new StartupChangeResult(
                Succeeded: false,
                IsEnabled: IsEnabled(),
                NoticeMessage: UpdateFailedNotice);
        }
    }
}
