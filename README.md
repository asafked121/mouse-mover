# Windows Mouse Mover

A super-friendly Windows 10/11 desktop utility that gently moves your mouse cursor and keeps your computer awake (and Microsoft Teams showing **Available**)—designed so anyone can install it from a single file, find it right in their taskbar, and learn how it works through a live, replayable interactive tutorial.

---

## Quickstart

### For Windows 10 / 11 Users (No Technical Setup Needed)

1. **Download:** Grab `MouseMover-Setup.exe` from the [GitHub Releases](https://github.com/asafked121/mouse-mover/releases) page (or from the latest passing [GitHub Actions run](https://github.com/asafked121/mouse-mover/actions) artifact `MouseMover-Windows-x64`).
2. **Install:** Double-click `MouseMover-Setup.exe`. It installs just for your account—**no administrator prompt** and no extra software required.
3. **Start (or take the tour):** Open **Mouse Mover** from the Start Menu and click **Start**. First time opening it? Try the built-in 1-minute **Tutorial**—you can skip or replay it anytime without changing your settings.
4. **Pick your pace:** **Every 3 minutes** is the default and keeps Microsoft Teams showing **Available**. You can also set an **Auto-stop timer** (*1 hour*, *2 hours*, *4 hours*, or *Never*).
5. **Keep it handy:**
   - **Minimize (`_`):** Keeps Mouse Mover on your **taskbar** with a status badge and quick hover **Start / Pause** button.
   - **Close (`×`):** Tucks it into the **system tray** near the clock so it keeps running in the background. On Windows 11, check the little **^** arrow if you don't see it. Right-click the icon and choose **Quit** to close completely.
   - **Pin it:** Right-click the Mouse Mover icon on your taskbar and choose **Pin to taskbar** for one-click access.
6. **Automatic yielding:** Whenever you move your mouse or type, Mouse Mover steps aside immediately and waits until you pause.
7. **Updates made easy:** Mouse Mover checks GitHub Releases quietly when it opens and politely asks if you'd like to update when a newer version is available. You can also click **Check for updates** anytime (in the main window or tray menu). Every update is checked against `SHA256SUMS.txt` before installing.
8. **Uninstall anytime:** Open Windows **Settings → Apps → Installed apps → Mouse Mover → Uninstall**. It cleanly removes the app, shortcuts, and any startup entry, and asks whether to remove your saved settings.

*(Optional integrity check)* On PowerShell, compare `Get-FileHash .\MouseMover-Setup.exe -Algorithm SHA256` against the matching line in `SHA256SUMS.txt`.

### For Developers

```bash
git clone git@github.com:asafked121/mouse-mover.git
cd mouse-mover
dotnet restore MouseMover.sln --locked-mode
dotnet build MouseMover.sln --no-restore -c Release
dotnet test tests/MouseMover.Core.Tests/MouseMover.Core.Tests.csproj --no-build -c Release
```

*(Works on macOS, Linux, and Windows with `.NET 8 SDK`, or `.NET 9 SDK` via `RollForward=Major` on the test project.)*

---

## Current Status

> **Phase 6 Complete — CI Passing on `windows-latest`**
> All 4 solution projects (`Core`, `Core.Tests`, `Platform.Windows`, `App`), the per-user Inno Setup installer ([installer/MouseMover.iss](installer/MouseMover.iss)), and the `windows-latest` CI/CD workflow ([.github/workflows/ci-release.yml](.github/workflows/ci-release.yml)) pass end to end with **0 warnings / 0 errors**, **30 / 30** tests passing, locked-mode `win-x64` restore, **0** vulnerable or third-party shipping NuGet packages, and a passing silent install/uninstall smoke test.

- **Active Phase:** Phase 6 Complete — Ready for **Phase 7** (Real-World Windows/Teams Validation)
- **Code Gate:** Open (**Gate B** approved)
- **Latest Green CI:** [Run #51891316229](https://github.com/asafked121/mouse-mover/actions/runs/51891316229)
- **Next Milestone:** Phase 7 — Extended Microsoft Teams validation on Windows 10/11, non-technical usability walkthrough & `v1.0.0` release sign-off

---

## Key Documents

| Document | Purpose |
| :--- | :--- |
| [AGENTS.md](AGENTS.md) | Authoritative rules, architecture, UX, security invariants, documentation, and memory protocol for all AI agents and contributors |
| [PLAN.md](PLAN.md) | Master Phase 0–7 roadmap with workstreams, deliverables, risks, and review gates |
| [docs/RESEARCH.md](docs/RESEARCH.md) | Phase 1 research report: Teams idle detection, sleep vs. activity APIs, jitter/micro-motion, self-input disambiguation, UIPI, and taskbar/tray UX |
| [docs/ARCHITECTURE_AND_UX.md](docs/ARCHITECTURE_AND_UX.md) | Phase 2 pre-code blueprint: 5-state FSM, Core interfaces, taskbar/tray UX, 5-step spotlight tutorial storyboard, settings schema, accessibility, and copy guide |
| [installer/MouseMover.iss](installer/MouseMover.iss) | Per-user Inno Setup installer script (`PrivilegesRequired=lowest`, zero UAC/admin prompt, clean uninstall) |
| [.github/workflows/ci-release.yml](.github/workflows/ci-release.yml) | Automated `windows-latest` CI/CD: locked restore, build, test, vulnerability & security audits, self-contained publish, signing, installer, `SHA256SUMS.txt`, and smoke test |
| [memory/INDEX.md](memory/INDEX.md) | Central Map of Content (MoC) for the ever-expanding, interconnected agent memory graph |
| [memory/timeline.md](memory/timeline.md) | Chronological log of milestones, phase transitions, and agent handoffs |

---

## Planned Features & Principles

- **Effortless, zero-admin installation:** Single self-contained Inno Setup installer (`MouseMover-Setup.exe`) with zero runtime prerequisites, per-user install (`%LOCALAPPDATA%\Programs\MouseMover`), no UAC/admin prompt, clean uninstall, Authenticode code signing, and `SHA256SUMS.txt`.
- **Taskbar-first & intuitive system tray:** Stays visible on the main Windows Taskbar when minimized (with active/paused badge and hover `Start`/`Pause` thumbnail controls); closes (`X`) cleanly to the System Tray with a friendly one-time plain-English tip. Never uses forced taskbar-pinning hacks.
- **Radical simplicity & live tutorial:** Plain, jargon-free English, one unmistakable **Start / Stop** button (color + icon + text), automatic yielding whenever you move the mouse or type, and an always-accessible, replayable spotlight tutorial (including a hands-on step and a 1-step visual **Pin to taskbar** tip).
- **Sound CS architecture:** `.NET 8 (LTS)` + C# + WPF with Clean Architecture (`MouseMover.Core`, `MouseMover.Platform.Windows`, `MouseMover.App`, `MouseMover.Core.Tests`), an explicit finite state machine, dependency injection, and cross-platform deterministic xUnit tests (core builds/tests on macOS, Linux, and Windows).
- **Security & privacy by design:** 100% offline with zero telemetry, least privilege (`asInvoker`), minimal auditable Win32 API surface (`SendInput`, `GetLastInputInfo`, `SetThreadExecutionState`), `System32`-only DLL search paths, validated `System.Text.Json` with atomic local writes, and pinned NuGet lockfiles.

---

## Build, Test & Packaging

Works on **macOS, Linux, and Windows** (`.NET 8 SDK`, or `.NET 9 SDK` via `RollForward=Major` configured on the test project):

```bash
dotnet restore MouseMover.sln --locked-mode
dotnet build MouseMover.sln --no-restore -c Release
dotnet test tests/MouseMover.Core.Tests/MouseMover.Core.Tests.csproj --no-build -c Release
dotnet list MouseMover.sln package --vulnerable --include-transitive
```

On **Windows** (or automatically via [.github/workflows/ci-release.yml](.github/workflows/ci-release.yml)):

```powershell
dotnet publish src/MouseMover.App/MouseMover.App.csproj --no-restore -c Release -r win-x64 --self-contained true -o publish/win-x64
iscc installer\MouseMover.iss
```

The installer (`installer/output/MouseMover-Setup.exe`) installs strictly per-user to `%LOCALAPPDATA%\Programs\MouseMover` with zero prerequisites and no administrator / UAC prompt. Verify downloads against the published `SHA256SUMS.txt`.

---

## For Contributors & AI Agents

1. Read [AGENTS.md](AGENTS.md) and [memory/INDEX.md](memory/INDEX.md) before starting any task.
2. Keep `MouseMover.Core` and `MouseMover.Core.Tests` strictly free of Win32, UI, or network dependencies.
3. Keep this `README.md` up to date whenever phase, status, features, architecture, or docs change.
4. Expand and cross-link [memory/](memory/INDEX.md) (and append to [memory/timeline.md](memory/timeline.md)) after every meaningful decision, research finding, or milestone.
5. Keep the workspace spotless—no stray scratch files, OS junk, or misplaced docs in the root directory (see [AGENTS.md Section 8.3](AGENTS.md)).
