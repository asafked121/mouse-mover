# AGENTS.md — Windows Mouse Mover

This document is the authoritative specification for all AI agents and contributors working on this repository. Read and follow every requirement before proposing changes, adding dependencies, or writing code.

---

## 1. Project Overview & Current Phase

> **CURRENT PHASE: IMPLEMENTATION — Phase 6 Complete.**
> All 4 solution projects (`Core`, `Core.Tests`, `Platform.Windows`, `App`), the per-user Inno Setup installer (`installer/MouseMover.iss`), and the automated `windows-latest` CI/CD workflow (`.github/workflows/ci-release.yml`) are complete with **0 warnings / 0 errors**, **30/30** deterministic tests passing, locked-mode `win-x64` restore, and **0** vulnerable or third-party shipping NuGet packages. Final phase: real-world Windows 10/11 & Teams validation (Phase 7).

**Goal:** Build a Windows 10/11 desktop utility that gently moves the mouse cursor and keeps the computer awake, designed so that **anyone**—including completely non-technical users—can install it from a single link or file, find it effortlessly in their taskbar, and learn how to use it via an interactive built-in tutorial.

**Non-negotiable pillars:**
1. **Effortless installation** — Single self-contained per-user installer, zero prerequisites, no admin prompt.
2. **Taskbar-first accessibility** — Always easy to find and control from the Windows taskbar and system tray.
3. **Radical simplicity** — Plain English, smart defaults, and an interactive spotlight tutorial.
4. **Sound CS principles** — Clean Architecture, explicit state machine, dependency injection, deterministic tests.
5. **Security & privacy by design** — Offline-only, least privilege, minimal auditable Win32 surface, supply-chain hygiene.

---

## 2. Technology Stack & Architecture (CS Principles)

### 2.1 Technology Stack
- **Runtime & Language:** `.NET 8 (LTS)` and `C#`
  - `net8.0` for platform-agnostic core logic and unit tests.
  - `net8.0-windows` for the Windows platform adapter and desktop UI.
- **UI Framework:** **WPF** (native Windows look, crisp High-DPI support, strong UI Automation / accessibility, mature taskbar & tray support, minimal runtime footprint). For the system tray icon, prefer built-in `System.Windows.Forms.NotifyIcon` inside `MouseMover.App` (zero third-party NuGet dependencies) alongside native WPF `TaskbarItemInfo`.
- **Installer:** **Inno Setup** producing a single self-contained per-user executable (`MouseMover-Setup.exe`).
- **Tests:** **xUnit** using deterministic fakes.

### 2.2 Cross-Platform Development Workflow
The maintainer may develop on **macOS** (or Linux):
- `MouseMover.Core` and `MouseMover.Core.Tests` **MUST** compile and pass `dotnet test` cleanly on macOS, Linux, and Windows.
- `MouseMover.Platform.Windows`, `MouseMover.App`, and the Inno Setup installer are built and verified on Windows via GitHub Actions (`windows-latest`).
- Never introduce Windows-only types or P/Invoke imports into `MouseMover.Core`.

### 2.3 Solution Layout (Clean Architecture / Separation of Concerns)

```text
src/
  MouseMover.Core/              # net8.0 — pure C# domain logic (ZERO UI or Win32 deps)
  MouseMover.Platform.Windows/  # net8.0-windows — thin, auditable Win32 P/Invoke adapters
  MouseMover.App/               # net8.0-windows — WPF MVVM UI, taskbar/tray, tutorial overlay
tests/
  MouseMover.Core.Tests/        # net8.0 — xUnit tests with fake IClock and mocked interfaces
installer/
  MouseMover.iss                # Inno Setup script (per-user, no admin required)
```

#### Layer Responsibilities
- **`MouseMover.Core`**
  - **Explicit finite state machine** for application lifecycle: `Idle`, `Active`, `YieldingToUser`, `Paused`, `Tutorial`. Do **not** model lifecycle with ad-hoc combinations of boolean flags.
  - **Scheduler** that triggers periodic gentle movement and enforces optional auto-stop timers.
  - **Settings schema, validation, and clamping** (guarantees safe bounds regardless of persisted input).
  - **Interactive tutorial step state machine** (tracks step index, completion conditions, `Back`/`Next`/`Skip`, and replay without mutating saved user settings).
  - **Platform abstraction interfaces:**
    - `IInputSimulator` — issues tiny relative cursor moves.
    - `IIdleTimeProvider` — reads elapsed time since the user's last input event.
    - `IPowerAssertion` — requests or releases display/system sleep prevention.
    - `ISettingsStore` — loads and atomically saves validated settings.
    - `IStartupManager` — reads/toggles opt-in per-user Windows startup entry.
    - `IClock` — provides current time and timer scheduling for deterministic testing.
- **`MouseMover.Platform.Windows`**
  - Implements Core interfaces using the minimal permitted Win32 APIs (`SendInput`, `GetLastInputInfo`, `SetThreadExecutionState`) and per-user `HKCU` startup management.
  - Contains no business logic, scheduling decisions, or UI concerns.
- **`MouseMover.App`**
  - WPF MVVM presentation layer consuming Core state and commands.
  - Manages taskbar button visuals, taskbar thumbnail toolbar controls, system tray icon/menu, and the interactive spotlight tutorial overlay.
- **`MouseMover.Core.Tests`**
  - Deterministic unit tests covering state transitions, user-activity yielding, interval/timer edge cases, settings validation/clamping, corrupted-file recovery, and tutorial flow.

### 2.4 Code Quality & Engineering Standards
- Enable across all projects:
  - `<Nullable>enable</Nullable>`
  - `<ImplicitUsings>enable</ImplicitUsings>`
  - `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in CI builds.
- Maintain a single repository `.editorconfig` enforcing consistent formatting, naming, and analyzer rules.
- **Error handling:** Handle exceptions at clear boundaries and display plain-English, actionable messages to the user. **Never** show raw stack traces, exception class names, or HRESULT hex codes to end users.
- **Logging:** Privacy-safe, size-capped rolling log files stored in `%LOCALAPPDATA%\MouseMover\logs`. Log lifecycle events and errors only—**never** log keystrokes, cursor coordinates over time, window titles, filenames, or any user content.

---

## 3. Easy Installation & Distribution

1. **Single Downloadable File:** Ship a single installer executable (e.g., `MouseMover-Setup.exe`) downloadable via a direct file share or GitHub Releases link.
2. **Zero Prerequisites:** Publish as **self-contained** so end users are **never** asked to install .NET, Python, Visual C++ redistributables, or run command-line scripts.
3. **Per-User Install (No Admin Prompt):**
   - Install to `%LOCALAPPDATA%\Programs\MouseMover`.
   - Use per-user Inno Setup privileges (`PrivilegesRequired=lowest`) so there is **no Administrator / UAC prompt**.
4. **Clean Uninstall:**
   - Register in Windows **Installed Apps** (`Apps & Features`).
   - Uninstaller cleanly removes application binaries, Start Menu shortcut, desktop shortcut (if created), and any opt-in startup registry entry.
   - Prompt or offer an option to delete saved user settings in `%LOCALAPPDATA%\MouseMover`.
5. **Release Integrity & Trust:**
   - Sign both the application executable and `MouseMover-Setup.exe` with **Authenticode code signing** to establish Windows SmartScreen reputation and prevent tamper warnings.
   - Publish a `SHA256SUMS.txt` file alongside every release artifact.

---

## 4. Taskbar & System Tray Integration

The app must always be effortless to find and control from the **Windows Taskbar**:

- **Taskbar Button (when open):**
  - Displays a clear, recognizable icon and visual state indicator (active vs. paused/stopped).
  - Provides **taskbar thumbnail toolbar controls** (`Start` / `Pause`) so users can toggle directly from the taskbar hover preview.
- **Persistent System Tray (Notification Area) Icon:**
  - Shows instant status via icon state (active vs. idle/paused) and plain-English tooltip (e.g., *"Mouse Mover — Running"* / *"Mouse Mover — Stopped"*).
  - **Left-click** opens or focuses the main window.
  - **Right-click** opens a concise, plain-English context menu:
    - `Start` / `Pause`
    - `Open`
    - `Tutorial`
    - `Quit`
- **Shortcuts & Optional Auto-Start:**
  - Always create a Start Menu shortcut.
  - Provide an **opt-in** *"Start with Windows"* toggle backed strictly by per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Default to **off** unless the user turns it on.
- **No Forced Taskbar Pinning (Strict OS & Security Rule):**
  - **NEVER** use undocumented registry edits, Shell COM hacks, or layout XML injection to force-pin the app to the Windows taskbar. Windows 10/11 blocks or restricts these techniques, and antivirus tools routinely flag them as suspicious.
  - Instead, include a simple 1-step visual tip inside the interactive tutorial showing users how to **right-click the taskbar icon → Pin to taskbar**.

---

## 5. User-Friendliness & Accessibility Standards

- **Plain, Jargon-Free English:** Write every label, tooltip, dialog, and tutorial message for a non-technical reader. Avoid terms such as `SendInput`, `jiggle`, `ms`, `daemon`, `thread`, `hook`, `execution state`, or `registry`.
- **Single Prominent Primary Control:** The main window centers on one unmistakable **Start / Stop** button. Always communicate state with **color + icon + text**—never color alone.
- **Smart, Unobtrusive Defaults:**
  - Tiny, barely perceptible relative micro-movement (e.g., `+1 px` then `-1 px` back to the exact starting position).
  - **Automatically yields to the user:** Check `GetLastInputInfo` before acting; if the user is moving the mouse or typing, enter `YieldingToUser` and wait until they are idle again so the app never fights the user.
  - Simple interval presets safely below Microsoft Teams' 5-minute Away threshold (e.g., *"Every 1 minute"*, *"Every 3 minutes"* (default), *"Every 4 minutes"*).
  - Optional **Auto-Stop Timer** (e.g., *"Stop after 1 hour"*, *"Stop after 2 hours"*, *"Never"*).
- **Accessibility & Display Quality:**
  - Enable **Per-Monitor V2 High-DPI** awareness so the UI stays crisp on laptops and multi-monitor setups.
  - Respect Windows **Light / Dark theme** and system font scaling settings.
  - Full **keyboard navigation** (logical tab order, visible focus indicators, standard shortcuts).
  - Set descriptive **Windows UI Automation** labels (`AutomationProperties.Name` and `HelpText`) on all interactive controls for screen readers.

---

## 6. Interactive Tutorial Specification

- **Always Accessible:** Include an always-visible **"Tutorial"** (or **"How it works"**) button in the main window and a `Tutorial` entry in the system tray menu.
- **First-Launch Offer:** May be offered once on first launch, and must always be **skippable in 1 click**.
- **Interactive Spotlight / Coach-Mark Tour:** Run directly over the live UI—**not** as a wall of text, PDF, or external webpage.
  - Dim the background and spotlight one real UI control at a time.
  - Display a short (1–2 sentence) plain-English callout with:
    - Step indicator (`Step X of Y`)
    - `Back`, `Next`, and `Skip` buttons
  - **Hands-on interactive step:** Include at least one step where the user actually clicks **Start** (or runs a safe live preview) and immediately observes the status change and gentle cursor nudge in action.
  - **Required topics covered:**
    1. Starting and stopping.
    2. Choosing how often it nudges the cursor & setting an optional auto-stop timer.
    3. How it automatically pauses whenever you move the mouse or type.
    4. Finding the app in the taskbar/system tray—and a 1-step visual tip to right-click the taskbar icon and choose **Pin to taskbar**.
- **Keyboard & Replay Rules:**
  - Fully keyboard-accessible (`Enter` / `Space` to advance, `Esc` to exit).
  - Replayable at any time without resetting, overwriting, or losing the user's saved settings.

---

## 7. Security & Privacy Invariants (Non-Negotiable)

Any change violating these invariants must be rejected.

### 7.1 Zero Telemetry & Scoped Update Checks
- **Zero telemetry, analytics, or crash uploads.**
- **Scoped GitHub Releases updater (user-authorized amendment — [Decision 010](memory/decisions/010-scoped-github-releases-updater.md)):** Read-only HTTPS `GET` requests are permitted **strictly** to `api.github.com`, `github.com`, `objects.githubusercontent.com`, and `release-assets.githubusercontent.com` solely to check for and download `asafked121/mouse-mover` updates, with manual redirect validation, constant-time SHA-256 verification against `SHA256SUMS.txt`, and explicit user confirmation before downloading/installing. No other network access is allowed.

### 7.2 Least Privilege
- Application manifest **MUST** declare `requestedExecutionLevel level="asInvoker"`.
- Never request administrator elevation / UAC.
- Never write to `Program Files`, `Windows`, or `HKLM`. All persistent data lives under `%LOCALAPPDATA%\MouseMover\`.

### 7.3 Minimal, Auditable Win32 API Surface
- **Permitted Win32 APIs:**
  - `SendInput` — strictly for relative mouse micro-movement (`MOUSEEVENTF_MOVE`).
  - `GetLastInputInfo` — strictly for reading the elapsed idle timestamp.
  - `SetThreadExecutionState` — strictly for sleep prevention while active.
- **Explicitly Forbidden:**
  - Global hooks (`SetWindowsHookEx`, `SetWinEventHook`).
  - Reading keyboard input, clipboard contents, or mouse history.
  - Screen capture / screenshots.
  - Window-title enumeration or foreground-app snooping.
  - Launching `cmd.exe`, `powershell.exe`, or arbitrary child processes / shells *(sole narrow exception: launching the SHA-256-verified `MouseMover-Setup-*.exe` inside `%LOCALAPPDATA%\MouseMover\updates\` with `UseShellExecute = false` after explicit user confirmation)*.
  - DLL injection, memory reading/writing of other processes.
  - Undocumented taskbar-pinning hacks (registry/COM/layout manipulation).

### 7.4 DLL Hijacking Prevention
- Every `[DllImport]` and `[LibraryImport]` declaration **MUST** be annotated with:
  ```csharp
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  ```
- Never load native libraries by relative or unverified path.

### 7.5 Safe Settings & File I/O
- Serialize/deserialize exclusively with `System.Text.Json` using strict, strongly typed DTOs.
- **Never** use `BinaryFormatter`, `NetDataContractSerializer`, `JavaScriptSerializer`, or polymorphic/type-name deserialization.
- **Validate and clamp** every value loaded from disk (e.g., minimum/maximum movement interval, auto-stop timer bounds, enum allowlists) to prevent corrupted-file crashes, integer overflows, or CPU spin loops.
- Handle missing, malformed, or unwritable settings gracefully by falling back to safe defaults and surfacing a plain-English notice when appropriate.
- **Atomic writes:** Save settings to a temp sibling file inside `%LOCALAPPDATA%\MouseMover\` and atomically replace the target file. Never use predictable filenames in shared `%TEMP%`.

### 7.6 Supply-Chain Hygiene
- Minimize third-party NuGet dependencies; prefer built-in `.NET` BCL APIs whenever feasible.
- Pin exact package versions and commit `packages.lock.json` (with restore locked mode enabled in CI).
- Run `dotnet list package --vulnerable --include-transitive` in CI and fail on known vulnerabilities.

### 7.7 CI/CD Verification
Configure automated GitHub Actions on `windows-latest` to perform on every push/PR and release:
1. Locked restore and build with warnings treated as errors.
2. Full `dotnet test` execution.
3. NuGet vulnerability audit (`dotnet list package --vulnerable`).
4. Self-contained publish and Inno Setup installer build (with Authenticode signing on release tags when signing secrets are configured).
5. `SHA256SUMS.txt` generation for release artifacts.

---

## 8. Living Documentation, Interconnected Memory & Workspace Hygiene

### 8.1 Always-Up-to-Date `README.md`
- `README.md` at the repository root is the single front door for both humans and agents and **MUST** stay accurate at all times.
- Whenever the project phase, status, features, installation steps, architecture, build/test commands, or key documents change, the agent making the change **MUST** update `README.md` in the same turn or commit.

### 8.2 Ever-Expanding, Interconnected Agent Memory (`memory/`)
Maintain a persistent, linked Markdown knowledge graph under `memory/`:

```text
memory/
  INDEX.md          # Central Map of Content (MoC) & live project snapshot
  timeline.md       # Append-only chronological log of milestones & handoffs
  decisions/        # Architectural & product decision records (NNN-short-title.md)
  concepts/         # Living domain & technical notes (research, OS quirks, UX patterns)
```

#### Mandatory Protocol for Every Agent
1. **Read before acting:** At the start of work, read `AGENTS.md` and `memory/INDEX.md`, then follow linked notes relevant to your task.
2. **Expand & connect after acting:** After any meaningful work (research, design decision, spec change, implementation, bug fix, test result, or phase transition):
   - Add or update the relevant note(s) in `memory/decisions/` or `memory/concepts/`.
   - Include a `## Related` section in every note with **bidirectional relative Markdown links** connecting it to related notes and repository docs.
   - Update `memory/INDEX.md` to reflect the current snapshot, new/updated notes, and open questions.
   - Append a dated entry to `memory/timeline.md` linking to affected notes and files.
3. **Never silently erase history:** Keep memory ever-expanding. When a decision changes, create a new decision record and mark the previous one `Superseded by [New Decision](...)` so future agents understand *why* things changed and avoid repeating mistakes.
4. **Keep memory clean & safe:** Never store secrets, credentials, tokens, or personal user data in `memory/`.

### 8.3 Workspace Hygiene
- **Minimal, uncluttered root:** Keep the repository root strictly limited to essential top-level files (`README.md`, `AGENTS.md`, `PLAN.md`, and—once implementation begins—`.gitignore`, `.editorconfig`, and the solution file) and canonical directories (`docs/`, `memory/`, `src/`, `tests/`, `installer/`, `.github/`). Never scatter ad-hoc notes, drafts, exports, logs, or one-off scripts in the root.
- **Zero stray, temporary, or generated artifacts:** Never leave scratch files, debug dumps, backups (`*.bak`, `*.old`, `*_tmp*`), screenshots, or test artifacts inside the workspace. Keep temporary scratch work outside the repo or delete it before finishing. Never commit build outputs (`bin/`, `obj/`, `publish/`, `TestResults/`), installer outputs, or OS/IDE junk (`.DS_Store`, `Thumbs.db`, `.vs/`, `.idea/`); enforce this with a strict `.gitignore` when Git/implementation starts.
- **One canonical home & no dead files:** Put research and specs in `docs/` and agent knowledge in `memory/`. Remove obsolete or orphaned files when replacing them (the only intentional historical archive is `memory/decisions/`, where superseded decisions stay linked).
- **Verify cleanliness before finishing:** Before ending any turn, check the workspace tree to confirm only intentional, properly placed files exist.

---

## 9. Rules for All Agents Working in This Repository

Before making any change, every agent **MUST** verify the following checklist:

- [ ] **Phase gate respected:** Do not write application code until the user explicitly requests implementation.
- [ ] **README up to date:** `README.md` reflects the current phase, status, docs, and usage/build steps.
- [ ] **Memory read & updated:** Consulted `memory/INDEX.md` before acting; recorded new decisions, findings, or milestones in `memory/` with bidirectional links, and updated `memory/INDEX.md` and `memory/timeline.md`.
- [ ] **Workspace clean:** Root directory is uncluttered; no stray scratch/temp files, build outputs, OS/IDE junk, or orphaned files remain.
- [ ] **Layer boundaries preserved:** No Win32, WPF, or Windows-only dependencies in `MouseMover.Core` or `MouseMover.Core.Tests`.
- [ ] **State machine integrity:** Lifecycle changes go through the explicit finite state machine, not ad-hoc booleans.
- [ ] **Tests included:** Every change to core logic, scheduling, settings validation, or tutorial flow includes deterministic xUnit tests using fake `IClock`/interfaces.
- [ ] **UX & accessibility checked:** All user-facing copy is plain English (no jargon); state uses color + icon + text; UI Automation labels and keyboard navigation are intact.
- [ ] **Security invariants intact:** Offline-only, `asInvoker`, only permitted Win32 APIs, `DllImportSearchPath.System32`, validated `System.Text.Json`, atomic `%LOCALAPPDATA%` writes, no forced taskbar pinning.
- [ ] **Dependencies justified:** Any new NuGet package is strictly necessary, pinned, reflected in `packages.lock.json`, and vulnerability-checked.
- [ ] **No silent compromises:** Never bypass a security invariant for convenience. If a future requirement conflicts with any rule in this document, **stop and ask the user** before proceeding.
