# Phase 2 Specification — Architecture, State Machine & UX Blueprint

- **Status:** Complete — Awaiting **Gate B** Approval & Code Authorization
- **Date:** 2026-12-25
- **Phase:** Phase 2 (Pre-Code Specification) → **Gate B** → Phase 3 (`MouseMover.Core` & `MouseMover.Core.Tests`)
- **Code Gate:** **LOCKED** (Specification Only — no `.cs`, `.csproj`, `.sln`, or installer files yet)
- **Research Basis:** [docs/RESEARCH.md](RESEARCH.md) & [Decision 005](../memory/decisions/005-gate-a-parameters-and-tray-approach.md)

> [!IMPORTANT]
> This blueprint specifies every state transition, interface contract, window behavior, tutorial step, settings rule, and accessibility label before a single line of application code is written. Approving **Gate B** explicitly lifts the `SPECIFICATION ONLY` gate so **Phase 3** can begin.

---

## Gate B Sign-Off Checklist

- [ ] **Lifecycle state machine:** 5 explicit states (`Idle`, `Active`, `YieldingToUser`, `Paused`, `Tutorial`), zero ad-hoc lifecycle booleans, clean power-assertion ownership, Auto-Stop & session lock/unlock rules.
- [ ] **Clean Architecture & contracts:** 4-project layout, strictly inward dependencies, 8 testable Core interfaces, single-instance named `Mutex` + `EventWaitHandle`, and privacy-safe rolling log cap (2 × 512 KB).
- [ ] **Taskbar-first & System Tray UX:** Minimize stays on main Taskbar with overlay badge + hover `Start`/`Pause` button; Close (`X`) hides to System Tray with one-time plain-English tip; built-in `System.Windows.Forms.NotifyIcon` (zero 3rd-party NuGet deps).
- [ ] **Interactive spotlight tutorial:** 5-step live coach-mark tour (hands-on `Start`/preview step, timing/Auto-Stop, automatic yielding, taskbar/tray, 1-step visual **Pin to taskbar** tip), replayable without mutating saved settings.
- [ ] **Settings, accessibility & plain English:** Strictly typed `System.Text.Json` schema, clamping, atomic temp-sibling saves, Per-Monitor V2 DPI, Light/Dark theme, tab order, UI Automation labels, and jargon-free copy table.
- [ ] **Authorize Phase 3:** Lift the `SPECIFICATION ONLY` gate to scaffold `MouseMover.Core` and `MouseMover.Core.Tests`.

---

## 1. Explicit Lifecycle Finite State Machine (Workstream 2.1)

Application lifecycle is governed exclusively by a single `AppLifecycleState` enum inside `MouseMoverStateMachine`. **No ad-hoc boolean flags** (`isRunning`, `isPaused`, `isYielding`, `inTutorial`) are permitted to represent lifecycle state.

```mermaid
stateDiagram-v2
    [*] --> Idle

    Idle --> Active : StartRequested [unlocked]
    Idle --> Paused : PauseRequested
    Idle --> Tutorial : TutorialStarted

    Active --> Idle : StopRequested / AutoStopExpired
    Active --> Paused : PauseRequested / SessionLocked
    Active --> YieldingToUser : RealUserInputDetected / PreNudgeUserActive
    Active --> Tutorial : TutorialStarted

    YieldingToUser --> Active : IdleGraceElapsed [unlocked]
    YieldingToUser --> Paused : PauseRequested / SessionLocked
    YieldingToUser --> Idle : StopRequested / AutoStopExpired
    YieldingToUser --> Tutorial : TutorialStarted

    Paused --> Active : StartRequested / ResumeRequested [unlocked]
    Paused --> Active : SessionUnlocked [autoResumeAfterLock]
    Paused --> Idle : StopRequested / AutoStopExpired
    Paused --> Tutorial : TutorialStarted

    Tutorial --> Idle : TutorialExited [priorState == Idle]
    Tutorial --> Paused : TutorialExited [priorState == Paused]
    Tutorial --> Active : TutorialExited [priorState == Active or YieldingToUser, unlocked]
```

### 1.1 Complete Transition Table

| From State | Triggering Event | Guard Condition | To State | `IPowerAssertion` | Scheduler / Timer Action | User-Visible Status |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `Idle` | `StartRequested` | Session unlocked | `Active` | `AcquireKeepAwake()` | Reset Auto-Stop deadline (if set); schedule next jittered nudge; start `1–2 s` poll | **Running** (green + play icon) |
| `Idle` | `StartRequested` | Session locked | `Paused` | Released | Do not nudge; mark `ResumeOnUnlock` | **Paused** (amber + pause icon) |
| `Idle` | `PauseRequested` | — | `Paused` | Released | No active timers | **Paused** |
| `Idle` | `TutorialStarted` | — | `Tutorial` | Released | Snapshot `priorState` & `UserSettings` (read-only) | **Tutorial** (blue + guide icon) |
| `Active` | `StopRequested` | — | `Idle` | `Release()` | Cancel nudge, poll & Auto-Stop timers | **Stopped** (neutral + stop icon) |
| `Active` | `AutoStopExpired` | Deadline reached | `Idle` | `Release()` | Cancel timers; emit plain-English notice (*"Stopped automatically after your timer ended."*) | **Stopped** |
| `Active` | `PauseRequested` | — | `Paused` | `Release()` | Cancel nudge & poll; preserve remaining Auto-Stop time (optional) or clear cleanly | **Paused** |
| `Active` | `SessionLocked` | OS lock event | `Paused` | `Release()` | Cancel nudge & poll; record `ResumeOnUnlock` reason | **Paused** |
| `Active` | `PreNudgeUserActive` | `idle < 15 s` at nudge time | `YieldingToUser` | Kept active | Cancel pending nudge; keep `1–2 s` poll & Auto-Stop running | **Waiting while you work** |
| `Active` | `RealUserInputDetected` | Past `500 ms` `AbsorptionGuard` & `tick != lastSelfInputTick` | `YieldingToUser` | Kept active | Cancel pending nudge; keep `1–2 s` poll & Auto-Stop running | **Waiting while you work** |
| `Active` | `TutorialStarted` | — | `Tutorial` | `Release()` | Pause normal scheduler; snapshot `priorState` & `UserSettings` | **Tutorial** |
| `YieldingToUser` | `IdleGraceElapsed` | `idle >= 15 s` & unlocked | `Active` | Already held | Schedule next jittered nudge; keep Auto-Stop deadline | **Running** |
| `YieldingToUser` | `StopRequested` | — | `Idle` | `Release()` | Cancel timers | **Stopped** |
| `YieldingToUser` | `AutoStopExpired` | Deadline reached | `Idle` | `Release()` | Cancel timers; emit Auto-Stop notice | **Stopped** |
| `YieldingToUser` | `PauseRequested` | — | `Paused` | `Release()` | Cancel timers | **Paused** |
| `YieldingToUser` | `SessionLocked` | OS lock event | `Paused` | `Release()` | Cancel timers; record `ResumeOnUnlock` reason | **Paused** |
| `YieldingToUser` | `TutorialStarted` | — | `Tutorial` | `Release()` | Snapshot `priorState` & `UserSettings` | **Tutorial** |
| `Paused` | `StartRequested` / `ResumeRequested` | Session unlocked | `Active` | `AcquireKeepAwake()` | Reset/start Auto-Stop (if set); schedule next jittered nudge; start `1–2 s` poll | **Running** |
| `Paused` | `SessionUnlocked` | `pauseReason == SessionLock` | `Active` | `AcquireKeepAwake()` | Reset idle baseline; schedule next jittered nudge; start `1–2 s` poll | **Running** |
| `Paused` | `StopRequested` / `AutoStopExpired` | — | `Idle` | Already released | Clear Auto-Stop & `pauseReason` | **Stopped** |
| `Paused` | `TutorialStarted` | — | `Tutorial` | Already released | Snapshot `priorState` & `UserSettings` | **Tutorial** |
| `Tutorial` | `TutorialPreviewNudge` | Inside Step 1 | `Tutorial` | Not acquired | Execute one gentle visible `~5 px` round-trip preview (does not touch saved settings) | **Tutorial** |
| `Tutorial` | `TutorialExited` | Restore snapshot | `priorState` (safe fallback `Idle` if locked) | Re-acquire **only** if returning to `Active` | Restore pre-tutorial state & untouched `UserSettings` | Matches restored state |

### 1.2 Key State Machine Invariants
1. **Sleep assertion ownership:** `IPowerAssertion` is held **if and only if** the state is `Active` or `YieldingToUser`. Entering `Idle`, `Paused`, `Tutorial`, or app shutdown **always** calls `Release()` (idempotent).
2. **Self-input disambiguation (from [RESEARCH.md](RESEARCH.md#5-self-input-vs-real-user-input-disambiguation-workstream-15)):**
   - `YieldGracePeriod` = `15 s` (`15_000 ms`).
   - Micro-motion round-trip completes inside `≤ 100 ms`.
   - Immediately after the round-trip, record `lastSelfInputTick = _idleTime.GetLastInputTick()` and start `AbsorptionGuard` (`500 ms`).
   - Poll every `1 s` (or `2 s` max). During `AbsorptionGuard`, ignore tick differences. Afterward, any `currentTick != lastSelfInputTick` triggers `RealUserInputDetected`.
   - Always calculate elapsed time with unsigned 32-bit modular arithmetic: `unchecked(currentTick - lastInputTick)`.
3. **Auto-Stop behavior:**
   - When transitioning `Idle` → `Active` (or `Paused` → `Active` without an active remaining countdown), compute `autoStopDeadline = clock.UtcNow + duration` (null for `Never`).
   - Auto-Stop still fires while in `YieldingToUser`, so walking away or finishing work always stops protection on schedule.
4. **Error boundaries:**
   - If `IInputSimulator.MoveRelative(...)` returns `false` (e.g., UIPI while an Administrator window is focused, or a transient OS failure): **do not crash**, **do not show stack traces/HRESULTs**, keep `IPowerAssertion` active, record a sanitized lifecycle log line (`"NudgeSkipped: input unavailable"`), and simply retry on the next jittered cycle.
   - If `IPowerAssertion.AcquireKeepAwake()` returns `false`: log sanitized warning, keep state consistent, and show a calm plain-English inline notice (*"Windows could not keep the display awake right now. Gentle nudges will still run."*).

> Note: `pauseReason` (`UserPaused` vs. `SessionLock`) is a single typed metadata property attached to the `Paused` state—never used to infer whether the app is running or stopped.

---

## 2. Clean Architecture & Interface Contracts (Workstream 2.4a)

### 2.1 Solution Layout & Dependency Direction

Dependencies point strictly **inward** toward `MouseMover.Core`. Neither `MouseMover.Core` nor `MouseMover.Core.Tests` may reference Windows APIs, WPF, WinForms, or any network namespace.

```text
src/
  MouseMover.Core/              # net8.0 — pure C# domain logic (ZERO UI, Win32, or network deps)
  MouseMover.Platform.Windows/  # net8.0-windows — minimal auditable Win32 P/Invoke adapters
  MouseMover.App/               # net8.0-windows — WPF MVVM UI, TaskbarItemInfo, NotifyIcon, Tutorial
tests/
  MouseMover.Core.Tests/        # net8.0 — deterministic xUnit tests (fake IClock, fake IRandomProvider)
installer/
  MouseMover.iss                # Inno Setup per-user installer (PrivilegesRequired=lowest)
```

```mermaid
flowchart LR
    App["MouseMover.App (net8.0-windows)"] --> Core["MouseMover.Core (net8.0)"]
    App --> Win["MouseMover.Platform.Windows (net8.0-windows)"]
    Win --> Core
    Tests["MouseMover.Core.Tests (net8.0)"] --> Core
```

### 2.2 Core Platform Abstraction Interfaces

*(Specification only — no `.cs` files created yet.)*

```csharp
namespace MouseMover.Core.Abstractions;

/// <summary>Issues tiny relative cursor moves (Win32: SendInput MOUSEEVENTF_MOVE only).</summary>
public interface IInputSimulator
{
    bool MoveRelative(int dx, int dy);
}

/// <summary>Reads 32-bit OS tick counts for idle detection (Win32: GetLastInputInfo).</summary>
public interface IIdleTimeProvider
{
    uint GetLastInputTick();
    uint GetCurrentTick();
}

/// <summary>Acquires/releases display and system sleep prevention (Win32: SetThreadExecutionState).</summary>
public interface IPowerAssertion : IDisposable
{
    bool AcquireKeepAwake();
    void Release();
}

/// <summary>Loads and atomically persists validated UserSettings under %LOCALAPPDATA%\MouseMover\.</summary>
public interface ISettingsStore
{
    SettingsLoadResult Load();
    SettingsSaveResult Save(UserSettings settings);
}

/// <summary>Reads/toggles opt-in per-user Windows startup (HKCU\...\Run, default off).</summary>
public interface IStartupManager
{
    bool IsEnabled();
    StartupChangeResult SetEnabled(bool enabled);
}

/// <summary>Deterministic time and one-shot timer abstraction for Core tests.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
    IDisposable Schedule(TimeSpan delay, Action callback);
}

/// <summary>Deterministic PRNG abstraction for testing jitter bounds and alternating axes.</summary>
public interface IRandomProvider
{
    int Next(int minInclusive, int maxExclusive);
}

/// <summary>Reports Windows session lock/unlock notifications (e.g., Win+L).</summary>
public interface ISessionStateMonitor
{
    bool IsSessionLocked { get; }
    event EventHandler? SessionLocked;
    event EventHandler? SessionUnlocked;
}
```

### 2.3 Core Domain Services
- **`MouseMoverStateMachine`** — Single source of truth for `AppLifecycleState`, transitions, `IPowerAssertion` ownership, Auto-Stop deadline, and raising `StateChanged` / `NoticeRaised` events.
- **`NudgeScheduler`** — Computes next jittered interval using `IRandomProvider` (`Every 1 min`: `45–75 s`, `Every 3 min`: `140–210 s`, `Every 4 min`: `200–255 s`), enforces `YieldGracePeriod` (`15 s`), runs `AbsorptionGuard` (`500 ms`), and manages the `1–2 s` idle poll.
- **`MotionPatternGenerator`** — Produces balanced net-zero relative micro-steps:
  - Normal nudge: alternates `(+1, 0) → (-1, 0)` / `(0, +1) → (0, -1)` (with random sign) separated by `40–80 ms`.
  - Tutorial preview nudge: single gentle visible `~5 px` round-trip (`+2, 0` → `+3, 0` → `-3, 0` → `-2, 0`, ~250 ms total).
- **`TutorialController`** — Manages the 5-step spotlight state machine (`StepIndex`, `CanGoBack`, `CanGoNext`, `Back()`, `Next()`, `Skip()`, `Complete()`, `Replay()`), holding a read-only snapshot of prior state and `UserSettings` so replay never mutates saved preferences.
- **`SettingsValidator`** — Pure static validator/clamping pipeline guaranteeing safe defaults for every field loaded from disk.

### 2.4 Single-Instance Activation & Privacy-Safe Logging
- **Single-instance mechanism (zero network sockets):**
  - Named per-user `Mutex`: `Local\MouseMover_SingleInstance`
  - Named per-user `EventWaitHandle`: `Local\MouseMover_ActivateEvent`
  - When a second instance launches, it signals `Local\MouseMover_ActivateEvent` and exits immediately; the running instance listens on a background thread and marshals window restore/focus to the WPF Dispatcher.
- **Privacy-safe rolling log:**
  - Location: `%LOCALAPPDATA%\MouseMover\logs\mousemover.log` (plus 1 rotated backup `mousemover.log.1`).
  - Cap: **512 KB per file (1 MB total max)**.
  - Allowed entries: App start/stop, version, state transitions (e.g., `Idle -> Active`), Auto-Stop fired, sanitized error codes/categories (e.g., `SettingsRecoveredToDefaults`, `NudgeSkipped`), startup toggle changed.
  - **Strictly forbidden in logs:** Keystrokes, cursor coordinates over time, window titles, filenames, clipboard data, usernames, or user content.

---

## 3. Taskbar-First Window & System Tray UX Spec (Workstream 2.2)

### 3.1 Main Window Wireframe

Compact, calm, single-column window (approx. `380 × 460` logical pixels, resizable font-safe layout with minimum width/height guards for 125%–200% scaling):

```text
+--------------------------------------------------+
|  [icon] Mouse Mover               [Tutorial] [_] [X] |
+--------------------------------------------------+
|  (optional subtle inline notice banner)          |
|  "Your saved settings couldn't be read, so       |
|   we reset them to safe defaults."          [OK] |
+--------------------------------------------------+
|                                                  |
|        [ (●)  ▶  Running — keeping awake ]       |  <-- color + icon + text
|                                                  |
|         +------------------------------+         |
|         |        ■   Stop              |         |  <-- primary button
|         +------------------------------+         |
|        Next gentle nudge in about 2 minutes      |  <-- calm plain-English hint
|                                                  |
|  ----------------------------------------------  |
|  How often to nudge                              |
|  [ Every 3 minutes (Recommended)            v ]  |
|                                                  |
|  Auto-stop timer                                 |
|  [ Never                                    v ]  |
|                                                  |
|  [ ] Start with Windows                          |  <-- opt-in, default OFF
|                                                  |
|  [ ?  How it works (Tutorial) ]                  |  <-- always visible
+--------------------------------------------------+
```

### 3.2 Visual State Indicators (Color + Icon + Text — Never Color Alone)

| Lifecycle State | Status Pill Color (Light / Dark safe) | Icon | Status Text | Primary Button | Tray Tooltip |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `Idle` | Neutral Slate | Stop square | **Stopped** | **Start** | `Mouse Mover — Stopped` |
| `Active` | Calm Green | Play / Pulse check | **Running** | **Stop** | `Mouse Mover — Running` |
| `YieldingToUser` | Soft Teal / Blue | Hand / Cursor pause | **Waiting while you work** | **Stop** | `Mouse Mover — Waiting while you work` |
| `Paused` | Warm Amber | Pause bars | **Paused** | **Resume** | `Mouse Mover — Paused` |
| `Tutorial` | Soft Blue | Spark / Compass | **Tutorial** | *(Spotlighted)* | `Mouse Mover — Tutorial` |

*(Contrast ratios must meet WCAG AA ≥ 4.5:1 for text in both Light and Dark Windows themes.)*

### 3.3 Window Lifecycle Behavior
- **Minimize (`_`):**
  - Keeps `ShowInTaskbar = true`. App remains unmistakably visible on the main Windows Taskbar—never lost inside Windows 11's tray overflow (`^`).
  - `TaskbarItemInfo.Overlay` shows a crisp state badge (green dot = Running/Waiting, amber bars = Paused, none = Stopped).
  - `TaskbarItemInfo.ThumbButtonInfos` provides **1 toggle thumbnail button** (`Start` when Stopped/Paused, `Pause` when Running/Waiting) — well under Windows' 7-button shell limit.
- **Close (`X`):**
  - Cancels shutdown, sets `ShowInTaskbar = false`, and calls `Hide()` so the app tucks cleanly into the System Tray while continuing protection if `Active`/`YieldingToUser`.
  - If `HasSeenCloseToTrayTip == false`, displays the friendly **one-time plain-English tip** (tray balloon/toast or non-blocking in-app notice right before hiding — exact wording in Section 5.4) and persists `HasSeenCloseToTrayTip = true`.
- **Single-instance relaunch / Tray left-click / Tray `Open`:**
  - Sets `ShowInTaskbar = true`, calls `Show()`, restores from `WindowState.Minimized` to `Normal`, and calls `Activate()`.

### 3.4 System Tray Integration (`System.Windows.Forms.NotifyIcon`)
- Enabled via `<UseWindowsForms>true</UseWindowsForms>` in `MouseMover.App.csproj` only (**zero third-party NuGet dependencies**).
- Properly disposed on `Quit` / `Application.Exit` so no ghost icon lingers in the notification area.
- **Left-click:** Opens/focuses main window.
- **Right-click context menu (4 concise plain-English items):**
  1. `Start` *(or `Pause` when running/waiting, `Resume` when paused)*
  2. `Open`
  3. `Tutorial`
  4. `Quit` *(the only action that exits the process completely; releases `IPowerAssertion`, saves pending state, disposes `NotifyIcon`, exits)*

---

## 4. Interactive Spotlight Tutorial Storyboard (Workstream 2.3)

### 4.1 Entry, Replay & Safety Rules
- **First launch:** If `HasSeenFirstLaunchTutorial == false`, show a calm, single-line welcome banner or modal offering **Take the 1-minute tour** vs. **Skip for now** (1-click dismiss, marks `HasSeenFirstLaunchTutorial = true`).
- **Always accessible:** Launchable anytime via the **How it works (Tutorial)** button in the main window or `Tutorial` in the System Tray menu.
- **Non-destructive replay:** Entering `Tutorial` snapshots `UserSettings` and `priorState`. Interacting with Step 1's live preview never changes saved preferences, never turns on *Start with Windows*, and restores the user's prior state cleanly upon `Finish` or `Skip`.

### 4.2 Spotlight Overlay Mechanics
- A translucent backdrop dims the main window (`~55%` opacity) with a crisp rounded cutout + focus ring around the single spotlighted control.
- An anchored callout card sits adjacent to the cutout (auto-flips above/below so it never clips off-screen at high font scaling) containing:
  - Step counter: **`Step X of 5`**
  - Plain-English title + **1–2 concise sentences**
  - Buttons: **`Back`** (disabled on Step 1), **`Next`** (or **`Done`** on Step 5), and **`Skip`**
- **Full keyboard support:**
  - `Enter` or `Space` advances to the next step (on Step 1, triggers the gentle preview or advances once tried).
  - `Esc` exits the tutorial immediately and restores the pre-tutorial snapshot.
  - `Tab` cycles cleanly within the callout card and spotlighted target control.
  - `AutomationProperties.Name` announces the step number, title, and instructions to Narrator.

### 4.3 5-Step Storyboard

| Step | Target Spotlight | Title | Plain-English Callout Copy | Interactive Requirement | Completion Condition |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **1 of 5** | Primary **Start / Stop** button | *Start with one click* | "Click **Start** (or press **Try a gentle nudge**) to keep your computer awake and Microsoft Teams showing **Available**. Don't worry—your mouse barely moves and returns right where it started." | **Hands-on step:** User clicks **Try a gentle nudge** / **Start** and sees status change + gentle visible `~5 px` round-trip preview nudge. | User tries the preview **or** clicks **Next** (never traps the user). |
| **2 of 5** | Interval & Auto-Stop selectors | *Pick your pace* | "Choose how often you'd like a gentle nudge—**Every 3 minutes** works great for most people. You can also set an **Auto-stop timer** so it turns itself off after 1, 2, or 4 hours." | Observational (read-only highlight). | User clicks **Next** or presses `Enter`/`Space`. |
| **3 of 5** | Status pill area | *It steps aside when you work* | "Whenever you move your mouse or type, Mouse Mover immediately pauses and shows **Waiting while you work**. It only starts nudging again after 15 seconds of stillness." | Observational. | User clicks **Next** or presses `Enter`/`Space`. |
| **4 of 5** | Window header / taskbar visual illustration | *Minimize vs. Close* | "Minimizing (`_`) keeps Mouse Mover right on your **taskbar** with quick hover controls. Closing (`X`) tucks it neatly into the corner tray—on Windows 11, check the little **^** arrow near the clock if you don't see it." | Observational (includes small clean vector illustration). | User clicks **Next** or presses `Enter`/`Space`. |
| **5 of 5** | Taskbar pin illustration | *Keep it one click away* | "Want Mouse Mover always easy to find? **Right-click** its icon on your taskbar and choose **Pin to taskbar**." | Observational (1-step visual tip — strictly user-initiated, zero OS hacks). | User clicks **Done** or presses `Enter`/`Space`/`Esc`. |

---

## 5. Settings Schema, Validation, Atomic I/O & Accessibility (Workstream 2.4b)

### 5.1 Settings JSON Schema (`%LOCALAPPDATA%\MouseMover\settings.json`)

Serialized strictly with `System.Text.Json` using a strongly typed DTO (no polymorphic deserialization, no type names):

```json
{
  "schemaVersion": 1,
  "intervalPreset": "Every3Minutes",
  "autoStopPreset": "Never",
  "startWithWindows": false,
  "hasSeenCloseToTrayTip": false,
  "hasSeenFirstLaunchTutorial": false
}
```

### 5.2 Validation & Clamping Rules

| Field | Allowed Values | Default on Missing / Invalid | Recovery Notice? |
| :--- | :--- | :--- | :--- |
| `schemaVersion` | `1` (integer) | `1` (migrate/clamp unknown versions safely) | Yes, if unreadable/corrupt |
| `intervalPreset` | `"Every1Minute"`, `"Every3Minutes"`, `"Every4Minutes"` | `"Every3Minutes"` | Yes, if unrecognized |
| `autoStopPreset` | `"Never"`, `"OneHour"`, `"TwoHours"`, `"FourHours"` | `"Never"` | Yes, if unrecognized |
| `startWithWindows` | `true` / `false` | `false` (opt-in only; reconciled against `HKCU` on startup) | No |
| `hasSeenCloseToTrayTip` | `true` / `false` | `false` | No |
| `hasSeenFirstLaunchTutorial` | `true` / `false` | `false` | No |

### 5.3 Atomic Save & Corruption Recovery Protocol
1. Ensure directory `%LOCALAPPDATA%\MouseMover\` exists.
2. Serialize DTO to a **sibling temp file** inside the same directory using a unique random name (`settings.json.<guid>.tmp`) — never shared `%TEMP%`.
3. Flush stream to disk (`Flush(flushToDisk: true)`).
4. Atomically replace target via `File.Move(tempPath, targetPath, overwrite: true)`.
5. On any exception, delete the temp file (best-effort), log a sanitized error category, keep the in-memory settings running, and show a plain-English notice (*"We couldn't save your settings right now, so your changes will apply for this session."*).
6. On corrupt/malformed JSON at load time: fall back to safe defaults and show a calm inline notice (*"Your saved settings couldn't be read, so we reset them to safe defaults."*).

### 5.4 Approved Plain-English Copy & Error Messages

Strictly free of banned jargon (`SendInput`, `jiggle`, `ms`, `daemon`, `thread`, `hook`, `execution state`, `registry`, stack traces, or HRESULT hex codes):

| Context | Approved Copy |
| :--- | :--- |
| **One-time Close (`X`) tip (running)** | *"Mouse Mover is still running in the corner. Closing this window tucks it into your system tray so your computer stays awake. Look near the clock (or click the **^** arrow) to bring it back, or right-click its icon and choose **Quit** to close completely."* |
| **One-time Close (`X`) tip (stopped)** | *"Mouse Mover is tucked away in the corner, ready whenever you need it. Look near the clock (or click the **^** arrow) to bring it back, or right-click its icon and choose **Quit** to close completely."* |
| **Auto-Stop expired notice** | *"Mouse Mover stopped automatically because your timer finished."* |
| **Corrupt settings notice** | *"Your saved settings couldn't be read, so we reset them to safe defaults."* |
| **Unwritable settings notice** | *"We couldn't save your settings right now, so your changes will apply for this session."* |
| **Startup toggle failed notice** | *"We couldn't update Start with Windows right now. Please try again."* |
| **Sleep assertion failed notice** | *"Windows couldn't keep the display awake right now. Gentle nudges will still run."* |
| **Elevated window (UIPI) help note** | *"If you're working inside an administrator window, Mouse Mover still keeps your computer awake—and gentle cursor nudges pick right back up as soon as you switch back to a regular app."* |

### 5.5 Accessibility & Display Quality Matrix
- **High-DPI:** Application manifest sets `<dpiAwareness>PerMonitorV2</dpiAwareness>` for crisp rendering across mixed-DPI laptops and external monitors.
- **Themes & Font Scaling:** Detect Windows Light/Dark preference via semantic brush tokens; use dynamic spacing (`Auto` / `MinHeight`) so 150%–200% Windows text scaling never clips buttons or labels.
- **Keyboard Tab Order:**
  1. Primary **Start / Stop** button
  2. **How often to nudge** dropdown
  3. **Auto-stop timer** dropdown
  4. **Start with Windows** checkbox/toggle
  5. **How it works (Tutorial)** button
  6. Notice banner **OK** button (only when visible)
- **Visible Focus Indicators:** Clear high-contrast 2px rounded focus ring on every focusable control.
- **Windows UI Automation Labels:**

| Control | `AutomationProperties.Name` | `AutomationProperties.HelpText` |
| :--- | :--- | :--- |
| Primary Button | `Start keeping computer awake` / `Stop keeping computer awake` / `Resume keeping computer awake` | `Starts or stops gentle cursor nudges and keeps your display awake.` |
| Status Pill | `Status: {Stopped / Running / Waiting while you work / Paused}` | `Shows whether Mouse Mover is currently active.` |
| Interval Dropdown | `How often to nudge` | `Choose how frequently Mouse Mover gently nudges the cursor.` |
| Auto-Stop Dropdown | `Auto-stop timer` | `Optionally stop Mouse Mover automatically after a set time.` |
| Start with Windows | `Start with Windows` | `When turned on, Mouse Mover opens automatically when you sign in to Windows.` |
| Tutorial Button | `How it works tutorial` | `Opens a short interactive tour of Mouse Mover.` |
| Tutorial Overlay | `Tutorial step {X} of 5: {Title}` | `Press Enter to continue, or Escape to close the tutorial.` |

---

## 6. Cross-Platform Development & Verification Readiness

- **`MouseMover.Core` & `MouseMover.Core.Tests` (`net8.0`):** Must build and pass `dotnet test` cleanly on macOS, Linux, and Windows CI (`windows-latest`).
  - *Environment note:* This macOS workstation currently has `.NET SDK 9.0.200` installed (with `Microsoft.NETCore.App 9.0.2`). In Phase 3, tests targeting `net8.0` will run seamlessly via `DOTNET_ROLL_FORWARD=Major` locally or after installing the .NET 8 runtime, while CI (`windows-latest`) pins `.NET 8` explicitly.
- **`MouseMover.Platform.Windows`, `MouseMover.App`, and `installer/MouseMover.iss`:** Built, audited, and packaged on `windows-latest` GitHub Actions CI in Phases 4–6.

---

## Related

- [PLAN.md](../PLAN.md)
- [AGENTS.md](../AGENTS.md)
- [README.md](../README.md)
- [docs/RESEARCH.md](RESEARCH.md)
- [Memory Index](../memory/INDEX.md)
- [Timeline](../memory/timeline.md)
- [Decision 001 — Tech Stack & Clean Architecture](../memory/decisions/001-tech-stack-and-clean-architecture.md)
- [Decision 002 — Taskbar, System Tray & UX Design](../memory/decisions/002-taskbar-tray-and-ux.md)
- [Decision 003 — Security & Privacy Invariants](../memory/decisions/003-security-and-privacy-invariants.md)
- [Decision 004 — Teams Presence Research Plan](../memory/decisions/004-teams-presence-research-plan.md)
- [Decision 005 — Gate A Parameters & Tray Approach](../memory/decisions/005-gate-a-parameters-and-tray-approach.md)
