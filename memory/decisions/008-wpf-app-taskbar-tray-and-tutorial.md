# Decision 008 — WPF Desktop App, Taskbar/Tray & Spotlight Tutorial

- **Status:** Active (Phase 5 Complete)
- **Date:** 2026-12-25
- **Phase:** Phase 5 — WPF Desktop UI, Taskbar/Tray Integration & Live Spotlight Tutorial

## Context

With `MouseMover.Core` ([006](006-gate-b-code-authorization-and-core-engine.md)) and `MouseMover.Platform.Windows` ([007](007-windows-platform-layer-audit.md)) complete, Phase 5 delivers `src/MouseMover.App/` implementing the full [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md) blueprint with zero third-party NuGet dependencies.

## Decision & Implementation

1. **Project & Manifest (`MouseMover.App.csproj`, `app.manifest`):**
   - `WinExe` (`net8.0-windows`), `<UseWPF>true</UseWPF>`, `<UseWindowsForms>true</UseWindowsForms>`, `<EnableWindowsTargeting>true</EnableWindowsTargeting>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and committed `packages.lock.json`.
   - `app.manifest` enforces `<requestedExecutionLevel level="asInvoker" uiAccess="false" />`.
   - High-DPI configured via `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>` in `.csproj` (resolving .NET 8 WinForms analyzer `WFAC010` cleanly instead of duplicating DPI XML in `app.manifest`).
2. **Services (`Services/`):**
   - `SingleInstanceCoordinator` — per-user named `Mutex` (`Local\MouseMover_SingleInstance`) + `EventWaitHandle` (`Local\MouseMover_ActivateEvent`), zero sockets.
   - `IconFactory` — programmatically renders crisp state-coded icons using pure managed **PNG-in-ICO** encoding (avoiding `Bitmap.GetHicon()` / `DestroyIcon` P/Invoke completely — zero GDI handle leaks and zero extra Win32 imports).
   - `TrayIconService` — built-in `System.Windows.Forms.NotifyIcon` with state tooltips (clamped ≤ 63 chars), left-click restore, 4-item menu (`Start`/`Pause`/`Resume`, `Open`, `Tutorial`, `Quit`), and one-time Close-to-Tray balloon tip mentioning the Windows 11 `^` arrow.
   - `ThemeService` — read-only `HKCU\...\Personalize\AppsUseLightTheme` listener updating semantic WCAG AA brush dictionaries live on theme changes.
3. **MVVM ViewModel & Views (`ViewModels/`, `App.xaml*`, `MainWindow.xaml*`):**
   - `MainViewModel` + `RelayCommand` + `OptionItem<T>` (zero 3rd-party MVVM packages).
   - Single prominent **Start / Stop / Resume** button, status pill using **color + icon + plain-English text**, interval presets (`Every 1 / 3 / 4 minutes`), Auto-Stop presets (`Never` / `1h` / `2h` / `4h`), opt-in *Start with Windows* toggle, dismissible notice banner, and calm UIPI help note.
   - Minimize (`_`) keeps `ShowInTaskbar = true` with `TaskbarItemInfo.Overlay` badge + `ThumbButtonInfo` hover control; Close (`X`) hides to tray with one-time tip; `Quit` cleanly releases `IPowerAssertion` and disposes `NotifyIcon`.
   - **5-step interactive spotlight tutorial overlay:** `CombinedGeometry` (`Exclude`) dynamic cutout + highlight ring + auto-flipping callout card, hands-on **Try a gentle nudge** preview on Step 1, clean inline visual tips for Steps 4 (Minimize vs. Close + `^`) & 5 (**Right-click taskbar icon → Pin to taskbar**), `Enter`/`Space`/`Esc` keyboard navigation, and non-destructive settings replay.
   - Full keyboard tab order (`TabIndex` 1–6), high-contrast focus visuals, and `AutomationProperties.Name` / `HelpText` on every interactive control.

## Verification & Audit Results

- `dotnet build MouseMover.sln --no-restore -c Release` → **0 warnings, 0 errors** across all **4** projects (`Core`, `Core.Tests`, `Platform.Windows`, `App` → `MouseMover.dll`).
- `dotnet test tests/MouseMover.Core.Tests/MouseMover.Core.Tests.csproj --no-build -c Release` → **30 passed, 0 failed** (44 ms).
- `dotnet list MouseMover.sln package --vulnerable --include-transitive` → **0 vulnerable packages** across all 4 projects (zero 3rd-party NuGet deps in all 3 shipping projects).
- Automated audit across all 11 source/XAML files + `app.manifest` + `.csproj` verified `asInvoker`, `PerMonitorV2`, zero P/Invoke imports in `App`, zero forbidden APIs, and zero banned jargon in XAML.
- *Runtime note:* Live Windows rendering, Light/Dark theme switching, Narrator walkthrough, taskbar thumbnail button interaction, and tray balloon behavior remain to be verified on Windows 10/11 in Phase 7.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [AGENTS.md](../../AGENTS.md)
- [README.md](../../README.md)
- [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md)
- [002 — Taskbar, System Tray & UX Design](002-taskbar-tray-and-ux.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [006 — Gate B Code Authorization & Core Engine](006-gate-b-code-authorization-and-core-engine.md)
- [007 — Windows Platform Layer & Win32 Surface Audit](007-windows-platform-layer-audit.md)