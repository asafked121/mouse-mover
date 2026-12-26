using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace MouseMover.App.Services;

/// <summary>
/// Reads the user's Windows Light/Dark app preference (read-only HKCU) and updates semantic
/// WPF brush resources meeting WCAG AA contrast ratios.
/// </summary>
public sealed class ThemeService : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private readonly ResourceDictionary _resources;
    private bool _disposed;

    public ThemeService(ResourceDictionary resources)
    {
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        ApplyCurrentTheme();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void ApplyCurrentTheme()
    {
        bool useLight = ShouldUseLightTheme();
        if (useLight)
        {
            SetBrush("WindowBackgroundBrush", 248, 250, 252);
            SetBrush("CardBackgroundBrush", 255, 255, 255);
            SetBrush("CardBorderBrush", 226, 232, 240);
            SetBrush("PrimaryTextBrush", 15, 23, 42);
            SetBrush("SecondaryTextBrush", 71, 85, 105);
            SetBrush("AccentBrush", 37, 99, 235);
            SetBrush("AccentHoverBrush", 29, 78, 216);
            SetBrush("DangerBrush", 185, 28, 28);
            SetBrush("NoticeBackgroundBrush", 239, 246, 255);
            SetBrush("NoticeBorderBrush", 147, 197, 253);
            SetBrush("SubtleButtonBrush", 241, 245, 249);
            SetBrush("SubtleButtonHoverBrush", 226, 232, 240);
            SetBrush("StatusIdleBgBrush", 241, 245, 249);
            SetBrush("StatusIdleFgBrush", 51, 65, 85);
            SetBrush("StatusActiveBgBrush", 220, 252, 231);
            SetBrush("StatusActiveFgBrush", 22, 101, 52);
            SetBrush("StatusYieldingBgBrush", 204, 251, 241);
            SetBrush("StatusYieldingFgBrush", 17, 94, 89);
            SetBrush("StatusPausedBgBrush", 254, 243, 199);
            SetBrush("StatusPausedFgBrush", 146, 64, 14);
            SetBrush("StatusTutorialBgBrush", 219, 234, 254);
            SetBrush("StatusTutorialFgBrush", 30, 64, 175);
        }
        else
        {
            SetBrush("WindowBackgroundBrush", 15, 23, 42);
            SetBrush("CardBackgroundBrush", 30, 41, 59);
            SetBrush("CardBorderBrush", 51, 65, 85);
            SetBrush("PrimaryTextBrush", 248, 250, 252);
            SetBrush("SecondaryTextBrush", 203, 213, 225);
            SetBrush("AccentBrush", 59, 130, 246);
            SetBrush("AccentHoverBrush", 96, 165, 250);
            SetBrush("DangerBrush", 220, 38, 38);
            SetBrush("NoticeBackgroundBrush", 30, 58, 138);
            SetBrush("NoticeBorderBrush", 96, 165, 250);
            SetBrush("SubtleButtonBrush", 51, 65, 85);
            SetBrush("SubtleButtonHoverBrush", 71, 85, 105);
            SetBrush("StatusIdleBgBrush", 51, 65, 85);
            SetBrush("StatusIdleFgBrush", 226, 232, 240);
            SetBrush("StatusActiveBgBrush", 20, 83, 45);
            SetBrush("StatusActiveFgBrush", 187, 247, 208);
            SetBrush("StatusYieldingBgBrush", 19, 78, 74);
            SetBrush("StatusYieldingFgBrush", 153, 246, 228);
            SetBrush("StatusPausedBgBrush", 120, 53, 15);
            SetBrush("StatusPausedFgBrush", 254, 240, 138);
            SetBrush("StatusTutorialBgBrush", 30, 58, 138);
            SetBrush("StatusTutorialFgBrush", 191, 219, 254);
        }
    }

    private void SetBrush(string key, byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        _resources[key] = brush;
    }

    private static bool ShouldUseLightTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, writable: false);
            if (key?.GetValue(AppsUseLightThemeValue) is int value)
            {
                return value != 0;
            }
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Fall back cleanly to Light theme.
        }

        return true;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(ApplyCurrentTheme);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
