# Agent Memory — Timeline

Append-only chronological record of project milestones, phase transitions, decisions, and agent handoffs. Add new entries at the bottom and link to all relevant notes and repository files.

---

## 2026-12-25

- **Initial specification created ([AGENTS.md](../AGENTS.md)):** Established non-negotiable engineering, UX, accessibility, interactive tutorial, taskbar/tray, installation, and security/privacy rules under the **Specification Only** phase gate (no code yet).
- **Master roadmap created ([PLAN.md](../PLAN.md)):** Defined Phase 0 through Phase 7 with **Gate A** (`docs/RESEARCH.md` review) and **Gate B** (`docs/ARCHITECTURE_AND_UX.md` approval before coding). Locked taskbar-first minimize, Close (`X`) to System Tray with one-time tip, and Teams presence research scope.
- **Living documentation & interconnected memory initialized:** Updated [AGENTS.md](../AGENTS.md) with Section 8 (always-up-to-date `README.md` and `memory/` knowledge graph protocol), created [README.md](../README.md), and seeded [INDEX.md](INDEX.md) with decision records:
  - [001 — Tech Stack & Clean Architecture](decisions/001-tech-stack-and-clean-architecture.md)
  - [002 — Taskbar, System Tray & UX Design](decisions/002-taskbar-tray-and-ux.md)
  - [003 — Security & Privacy Invariants](decisions/003-security-and-privacy-invariants.md)
  - [004 — Teams Presence Research Plan](decisions/004-teams-presence-research-plan.md)
  - **Current state:** Phase 0 complete pending user approval to begin Phase 1 research.
- **Workspace hygiene rules added:** Updated [AGENTS.md](../AGENTS.md) (Section 8.3 & Section 9 checklist) and [README.md](../README.md) to enforce a minimal root directory, zero stray/temp/OS/build artifacts, one canonical home per file type, and end-of-turn cleanliness checks.
- **Phase 1 research completed ([docs/RESEARCH.md](../docs/RESEARCH.md)) — Ready for Gate A Review:** Completed all six Phase 1 workstreams while keeping the **Specification Only** code gate locked. Created linked concept notes:
  - [Teams Idle & Sleep Mechanics](concepts/teams-idle-and-sleep-mechanics.md)
  - [Natural Motion & Self-Input Disambiguation](concepts/natural-motion-and-self-input-disambiguation.md)
  - [Windows UIPI & Taskbar/Tray Realities](concepts/windows-uipi-and-taskbar-tray-realities.md)
  - Updated [004 — Teams Presence Research Plan](decisions/004-teams-presence-research-plan.md), [INDEX.md](INDEX.md), and [README.md](../README.md).
  - **Key recommendation:** Replace *"Every 5 minutes"* preset with **"Every 4 minutes"** (`200–255 s`) to stay safely under Teams' non-configurable 5-minute `Away` threshold; use built-in `System.Windows.Forms.NotifyIcon` (zero 3rd-party NuGet deps) + WPF `TaskbarItemInfo`; use hook-free `AbsorptionGuard` (`500 ms`) for self-input disambiguation.
  - **Current state:** Phase 1 complete, awaiting user sign-off at **Gate A** before drafting Phase 2 (`docs/ARCHITECTURE_AND_UX.md`).
- **Gate A approved & Phase 2 specification completed ([docs/ARCHITECTURE_AND_UX.md](../docs/ARCHITECTURE_AND_UX.md)) — Ready for Gate B Review:**
  - Recorded [005 — Gate A Parameters & Tray Approach](decisions/005-gate-a-parameters-and-tray-approach.md) and applied the two minor clarifications to [AGENTS.md](../AGENTS.md) (§2.1 built-in `NotifyIcon`, §5 `Every 1 / 3 / 4 minutes` presets) while keeping the `SPECIFICATION ONLY` code gate locked.
  - Authored complete Phase 2 blueprint covering the 5-state explicit FSM, 8 Core interface contracts, single-instance named `Mutex`/`EventWaitHandle`, privacy-safe rolling log cap (2 × 512 KB), taskbar-first & Close-to-Tray UX, 5-step interactive spotlight tutorial storyboard, validated atomic `System.Text.Json` schema, Per-Monitor V2 DPI, accessibility/UI Automation labels, and jargon-free copy table.
  - Updated [004 — Teams Presence Research Plan](decisions/004-teams-presence-research-plan.md), [INDEX.md](INDEX.md), and [README.md](../README.md).
  - **Current state:** Phase 2 complete, awaiting **Gate B** approval to lift the `SPECIFICATION ONLY` gate and start **Phase 3** (`MouseMover.Core` & `MouseMover.Core.Tests`).
- **Gate B approved & Phase 3 implemented (`MouseMover.Core` & `MouseMover.Core.Tests`):**
  - Recorded [006 — Gate B Code Authorization & Core Engine](decisions/006-gate-b-code-authorization-and-core-engine.md) and updated [AGENTS.md](../AGENTS.md) Section 1 banner to reflect implementation status.
  - Added `.gitignore`, `.editorconfig`, `MouseMover.sln`, `src/MouseMover.Core/` (`net8.0`, zero NuGet/Win32/UI/network deps), `tests/MouseMover.Core.Tests/` (`net8.0`, xUnit pinned lockfiles).
  - Implemented explicit 5-state `MouseMoverStateMachine`, hook-free self-input disambiguation, `IdleTickMath` wraparound safety, `NudgeTimingPolicy`, `MotionPatternGenerator`, `SettingsValidator`, `AtomicFileSettingsStore`, 5-step `TutorialController`, and deterministic test fakes.
  - Verified: `dotnet build` **0 warnings / 0 errors**, `dotnet test` **30 / 30 passed** (0.44 s on macOS), and `dotnet list package --vulnerable --include-transitive` **0 vulnerable packages**.
  - Updated [INDEX.md](INDEX.md) and [README.md](../README.md).
  - **Current state:** Phase 3 complete; ready to begin **Phase 4** (`MouseMover.Platform.Windows`).
- **Phase 4 implemented & audited (`MouseMover.Platform.Windows`):**
  - Recorded [007 — Windows Platform Layer & Win32 Surface Audit](decisions/007-windows-platform-layer-audit.md) and updated [AGENTS.md](../AGENTS.md) Section 1 banner.
  - Added `src/MouseMover.Platform.Windows/` (`net8.0-windows`, `EnableWindowsTargeting=true`, zero 3rd-party NuGet deps, `packages.lock.json` committed) with `NativeMethods.cs` (strictly `SendInput`, `GetLastInputInfo`, `SetThreadExecutionState` with `DllImportSearchPath.System32`), `WindowsInputSimulator`, `WindowsIdleTimeProvider`, `WindowsPowerAssertion`, `WindowsStartupManager` (`HKCU` only), `WindowsSessionStateMonitor`, `SystemClock`, `SystemRandomProvider`, `WindowsAppDataPaths`, and `RollingFileLogger` (2 × 512 KB cap).
  - Verified: `dotnet build` **0 warnings / 0 errors** across all 3 projects, `dotnet test` **30 / 30 passed**, `dotnet list package --vulnerable --include-transitive` **0 vulnerable packages**, and automated Win32 surface audit clean.
  - Updated [INDEX.md](INDEX.md) and [README.md](../README.md).
  - **Current state:** Phase 4 complete; ready to begin **Phase 5** (`MouseMover.App`).
- **Phase 5 implemented & audited (`MouseMover.App`):**
  - Recorded [008 — WPF Desktop App, Taskbar/Tray & Spotlight Tutorial](decisions/008-wpf-app-taskbar-tray-and-tutorial.md) and updated [AGENTS.md](../AGENTS.md) Section 1 banner.
  - Added `src/MouseMover.App/` (`net8.0-windows`, `UseWPF=true`, `UseWindowsForms=true`, `ApplicationHighDpiMode=PerMonitorV2`, `EnableWindowsTargeting=true`, `asInvoker` manifest, zero 3rd-party NuGet deps, `packages.lock.json` committed).
  - Implemented `SingleInstanceCoordinator`, `IconFactory` (100% managed PNG-in-ICO, zero GDI handle leaks / P/Invoke), `TrayIconService` (built-in `NotifyIcon`), `ThemeService` (live Light/Dark), `MainViewModel`, `App.xaml*`, and `MainWindow.xaml*` (taskbar badge + hover button, Close-to-Tray with one-time tip, 5-step interactive spotlight tutorial overlay, UI Automation labels, and keyboard navigation).
  - Verified: `dotnet build` **0 warnings / 0 errors** across all 4 projects, `dotnet test` **30 / 30 passed**, `dotnet list package --vulnerable --include-transitive` **0 vulnerable packages**, and automated security/jargon audit passed.
  - Updated [INDEX.md](INDEX.md) and [README.md](../README.md).
  - **Current state:** Phase 5 complete; ready to begin **Phase 6** (Inno Setup installer & CI/CD).
- **Phase 6 implemented (`installer/MouseMover.iss` & `.github/workflows/ci-release.yml`):**
  - Recorded [009 — Per-User Inno Setup Installer & CI/CD Pipeline](decisions/009-per-user-installer-and-cicd-pipeline.md) and updated [AGENTS.md](../AGENTS.md) Section 1 banner.
  - Added `<RuntimeIdentifiers>win-x64</RuntimeIdentifiers>` to `MouseMover.App.csproj` and refreshed `packages.lock.json` (`dotnet restore --locked-mode` passed across all 4 projects).
  - Created per-user Inno Setup installer (`PrivilegesRequired=lowest`, `%LOCALAPPDATA%\Programs\MouseMover`, Start Menu shortcut, optional Desktop shortcut, `AppMutex`, `HKCU` startup cleanup, interactive settings deletion prompt, zero forced taskbar pinning).
  - Created `windows-latest` GitHub Actions workflow covering locked restore, Release build, unit tests, vulnerability audit gate, static security check, self-contained `win-x64` publish, optional Authenticode signing + temp-cert cleanup, Inno Setup compile, `SHA256SUMS.txt`, silent install/uninstall smoke test, and tag-based GitHub Release publishing.
  - Verified: `dotnet build` **0 warnings / 0 errors**, `dotnet test` **30 / 30 passed**, `dotnet list package --vulnerable --include-transitive` **0 vulnerable packages**, YAML & Inno script checks passed.
  - Updated [INDEX.md](INDEX.md) and [README.md](../README.md).
  - **Current state:** Phase 6 complete; ready for **Phase 7** (real-world Windows 10/11 & Teams validation).
- **Scoped GitHub Releases updater & `v1.0.1` auto-release:**
  - `v1.0.1` (custom multi-resolution Windows 11-style `MouseMover.ico`) auto-published cleanly via CI run `51893672830`.
  - Recorded [010 — Scoped GitHub Releases Updater](decisions/010-scoped-github-releases-updater.md) amending [AGENTS.md](../AGENTS.md) §7.1/§7.3 and [003](decisions/003-security-and-privacy-invariants.md) with user approval.
  - Added pure `UpdateModels`, `IUpdateService`, `UpdateReleaseParser` (with deterministic unit tests), `GitHubUpdateService` (HTTPS allowlist, manual redirect check, constant-time SHA-256 verification), **Check for updates** button (window + tray), and silent startup check that politely asks before updating.
- **Native macOS edition implemented (`src/MouseMover.MacOS/` & `installer/build-macos-dmg.sh`):**
  - Recorded [011 — Native Swift / SwiftUI macOS Edition](decisions/011-macos-native-swiftui-app.md) after user selected native Swift/SwiftUI over Avalonia.
  - Added zero-dependency Swift Package (`MouseMoverMacCore`, `MouseMoverMac`, `MouseMoverMacCoreTests`) mirroring the 5-state FSM, jittered presets (`Every 1 / 3 / 4 min`), balanced `±1 px` round-trip motion, atomic JSON settings, 5-step macOS spotlight tutorial (Menu Bar & **Keep in Dock** tip), Accessibility permission guidance, and scoped GitHub Releases updater (`MouseMover-macOS.dmg` + `SHA256SUMS.txt`).
  - Added `installer/build-macos-dmg.sh` (headless `CoreGraphics` `.icns` generator, `xattr -cr` cleanup, `codesign`, `hdiutil` DMG + `/Applications` symlink, `SHA256SUMS-macOS.txt`).
  - Extended `.github/workflows/ci-release.yml` with `build-test-package-macos` (`macos-latest`, universal binary, static security check, DMG smoke test) and combined `SHA256SUMS.txt` publishing.
  - Verified: `swift test` **23 / 23 passed**, `swift build -c release` **0 warnings / 0 errors** (~1.1 MB binary), macOS static security invariant check passed.
  - Updated [INDEX.md](INDEX.md), [README.md](../README.md), and `.gitignore`.
