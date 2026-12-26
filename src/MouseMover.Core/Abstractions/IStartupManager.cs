using MouseMover.Core.Settings;

namespace MouseMover.Core.Abstractions;

/// <summary>Reads and toggles opt-in per-user Windows startup (HKCU\...\Run, default off).</summary>
public interface IStartupManager
{
    bool IsEnabled();
    StartupChangeResult SetEnabled(bool enabled);
}
