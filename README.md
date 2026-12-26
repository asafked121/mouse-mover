# Windows Mouse Mover

A super-friendly Windows 10/11 desktop utility that gently moves your mouse cursor and keeps your computer awake (and Microsoft Teams showing **Available**)—designed so anyone can install it from a single file, find it right in their taskbar, and learn how it works through a live, replayable interactive tutorial.

---

## Current Status

> **Phase 6 Complete — Installer & CI/CD Pipeline Ready**
> All 4 solution projects (`Core`, `Core.Tests`, `Platform.Windows`, `App`), the per-user Inno Setup installer ([installer/MouseMover.iss](installer/MouseMover.iss)), and the `windows-latest` CI/CD workflow ([.github/workflows/ci-release.yml](.github/workflows/ci-release.yml)) are complete with **0 warnings / 0 errors**, **30 / 30** tests passing, locked-mode `win-x64` restore, and **0** vulnerable or third-party shipping NuGet packages.

- **Active Phase:** Phase 6 Complete — Ready for **Phase 7** (Real-World Windows/Teams Validation)
- **Code Gate:** Open (**Gate B** approved)
- **Next Milestone:** Phase 7 — Windows 10/11 CI run, extended Microsoft Teams validation, non-technical usability walkthrough & v1.0 sign-off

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
dotnet publish src/MouseMover.App/MouseMover.App.csproj --no-restore -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -o publish/win-x64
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
