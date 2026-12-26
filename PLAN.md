# Windows Mouse Mover — Master Project Plan

> **Current Phase: Specification & Planning Only (No Code Yet)**
> No application source code, project files, scripts, or installer configurations will be created until Phase 1 research is reviewed, Phase 2 specification is approved, and implementation is explicitly authorized.

---

## 1. Product Vision & Non-Negotiable Pillars

**Vision:** Build a Windows 10/11 desktop utility that keeps Microsoft Teams showing **Available** and prevents the computer from falling asleep through gentle, natural cursor movement—designed so that **anyone**, including completely non-technical users, can install it in seconds, find it effortlessly in their taskbar, and learn it through a live, replayable interactive tutorial.

**Authoritative Reference:** All phases follow the rules, architecture layers, and security invariants defined in [AGENTS.md](file:///Users/asafkedar/Documents/Coding%20projects/mouse%20mover/AGENTS.md).

### Non-Negotiable Pillars
1. **Effortless installation** — Single self-contained per-user installer (`MouseMover-Setup.exe`), zero prerequisites, and no administrator / UAC prompt.
2. **Taskbar-first visibility & intuitive tray behavior** — Stays visible on the main Windows Taskbar when minimized so users never lose it in Windows 11's hidden tray overflow; hides cleanly to the System Tray when closed (`X`) with a friendly one-time plain-English tip explaining that it is still running and how to quit.
3. **Radical simplicity & replayable tutorial** — Plain, jargon-free English, one unmistakable Start/Stop control, smart defaults, and an interactive spotlight tutorial that can be replayed at any time without changing saved settings.
4. **Natural, unobtrusive Teams presence keeping** — Research-backed, randomized human-like timing and tiny micro-movements operating strictly within standard user-mode Windows APIs.
5. **Clean Architecture & deterministic testing** — Platform-agnostic core domain logic tested deterministically on macOS, Linux, and Windows CI, completely separated from thin Windows adapters and the WPF presentation layer.
6. **Security & privacy by design** — 100% offline, zero telemetry, least privilege (`asInvoker`), minimal auditable Win32 surface, validated atomic local settings, and signed releases with SHA-256 checksums.

---

## 2. Phase Overview & Review Gate Map

```mermaid
flowchart LR
    P0["Phase 0: Product Plan and Alignment"] --> P1["Phase 1: Teams and OS Research"]
    P1 --> GA{"Gate A: Review RESEARCH.md"}
    GA --> P2["Phase 2: UX, State Machine and Architecture Spec"]
    P2 --> GB{"Gate B: Approve Spec and Lift Code Gate"}
    GB --> P3["Phase 3: Core Engine and Unit Tests"]
    P3 --> P4["Phase 4: Windows Platform Layer"]
    P4 --> P5["Phase 5: WPF UI, Taskbar, Tray and Tutorial"]
    P5 --> P6["Phase 6: Installer and Automated CI/CD"]
    P6 --> P7["Phase 7: Teams Validation and Sign-Off"]
```

| Phase | Focus Area | Primary Deliverable | Environment | Exit Gate |
| :--- | :--- | :--- | :--- | :--- |
| **Phase 0** | Product plan & alignment | `PLAN.md` | Any / macOS | User reviews and accepts roadmap |
| **Phase 1** | Teams idle detection & natural presence research | `docs/RESEARCH.md` | Any / macOS (+ Windows reference checks) | **Gate A:** User approves research findings & movement/timing parameters |
| **Phase 2** | UX storyboard, state machine & architecture spec | `docs/ARCHITECTURE_AND_UX.md` | Any / macOS | **Gate B:** User approves design & explicitly authorizes code implementation |
| **Phase 3** | Cross-platform Core engine & deterministic tests | `MouseMover.Core` & `MouseMover.Core.Tests` | macOS, Linux & Windows | Clean build & full deterministic unit test pass |
| **Phase 4** | Minimal auditable Windows platform layer | `MouseMover.Platform.Windows` | Windows CI / Windows VM | Security audit of Win32 surface & manual hardware check |
| **Phase 5** | WPF UI, taskbar/tray & live spotlight tutorial | `MouseMover.App` | Windows CI / Windows VM | Full UX, accessibility & tutorial walkthrough pass |
| **Phase 6** | Per-user installer, signing & CI/CD pipeline | `MouseMover-Setup.exe`, CI workflows, `SHA256SUMS.txt` | Windows CI (`windows-latest`) | Clean no-admin install/uninstall & vulnerability-free audit |
| **Phase 7** | Real-world Teams validation & security sign-off | Validation checklist & release readiness report | Windows 10 & 11 machines | Extended Teams tests, non-technical usability test & final security audit |

---

## 3. Detailed Phase-by-Phase Breakdown

### Phase 0 — Product Plan & Alignment *(Current)*

- **Goal:** Establish a shared, code-free master plan covering research, UX, architecture, security, packaging, and validation before any technical decisions are locked.
- **Detailed Work Breakdown:**
  - Confirm scope of **Teams presence research** (keeping Teams `Available` using natural randomized timing and micro-motion vs. robotic pattern heuristics, strictly within standard user-mode Windows APIs).
  - Lock **taskbar and system tray lifecycle** (stays on main Taskbar when minimized; hides to System Tray on Close `X` with a friendly one-time tip).
  - Confirm **Phase 1 deliverable** (`docs/RESEARCH.md` with a dedicated review gate prior to locking movement parameters).
  - Align roadmap with all [AGENTS.md](file:///Users/asafkedar/Documents/Coding%20projects/mouse%20mover/AGENTS.md) constraints (offline-only, no admin prompt, Clean Architecture, plain-English UX, replayable interactive tutorial).
- **Deliverables:**
  - `PLAN.md` in the repository root.
- **Exit Criteria:** User agrees with the phase structure, scope, and review gates, and gives the go-ahead to begin Phase 1 research.

---

### Phase 1 — Research: Microsoft Teams Idle Detection & Natural Presence Mechanics

- **Goal:** Gather verified, factual findings on how Microsoft Teams and Windows determine user presence/activity and design unobtrusive, natural movement and timing behavior strictly within permitted user-mode APIs.
- **Detailed Work Breakdown:**
  - **Workstream 1.1 — Teams Presence & OS Idle Signals:**
    - Investigate how New Teams (WebView2 desktop client), classic/web Teams (Chromium-based Idle Detection mechanisms), and the Windows shell decide when to switch status from `Available` to `Away`.
    - Document typical idle thresholds, how `GetLastInputInfo` is consulted, whether Teams needs foreground focus or works in the background/minimized, and how Windows screen lock affects presence.
  - **Workstream 1.2 — Sleep Prevention vs. Activity Reset:**
    - Separate the two independent mechanisms: display/system sleep assertions (`SetThreadExecutionState`) keep the monitor and PC awake, whereas simulated relative cursor movement (`SendInput`) resets Windows idle time so Teams stays `Available`.
    - Confirm how both behave together with corporate power-plan timeouts and manual screen locking.
  - **Workstream 1.3 — Natural Timing & Micro-Motion vs. Pattern Heuristics:**
    - Compare rigid fixed-interval back-and-forth nudges (`+1 px` / `-1 px` at exact intervals) against human-like randomized timing jitter around the user's chosen preset and tiny, smooth multi-step micro-movements that return cleanly to the resting position.
    - Verify that proposed movements never disrupt reading, clicking, hover tooltips, drag-and-drop, presentations, or full-screen video playback.
    - Document realistic trade-offs and avoid relying on brittle or undocumented evasion tricks.
  - **Workstream 1.4 — Standard User-Mode API Boundaries & OS Behavior:**
    - Document how standard user-mode simulated input behaves on Windows 10 and Windows 11, including OS-level injected-input metadata exposed to low-level observers.
    - Analyze User Interface Privilege Isolation (UIPI) behavior when an elevated (Administrator) window is currently focused and the utility runs as a standard `asInvoker` user process.
    - Record clearly why staying strictly in user-mode—without kernel drivers, global hooks, or process/window snooping—is essential for security, antivirus reputation, maintainability, and zero-admin installation.
  - **Workstream 1.5 — Self-Input vs. Real User Input Disambiguation:**
    - Design a clean, deterministic strategy for distinguishing the app's own brief cursor nudge from genuine user mouse or keyboard activity.
    - Ensure the app never mistakenly enters `YieldingToUser` because of its own movement, while still yielding immediately whenever the user touches the mouse or keyboard.
  - **Workstream 1.6 — Windows 10/11 Taskbar & Tray UX Realities:**
    - Document Windows 11 system tray overflow behavior (where newly installed icons can be tucked behind the chevron menu by default).
    - Document taskbar thumbnail toolbar button constraints and confirm the exact user-assisted **right-click taskbar icon → Pin to taskbar** flow (zero forced pinning hacks).
- **Deliverables:**
  - `docs/RESEARCH.md` containing cited findings, a comparison/trade-off table of movement and timing approaches, recommended default parameters (interval jitter ranges, micro-motion patterns, idle-yield grace window), known Windows limitations, and any proposed clarifications to `AGENTS.md` (if needed).
- **Exit Criteria — Gate A:**
  - User reviews `docs/RESEARCH.md` and signs off on the recommended movement, timing jitter, and self-input disambiguation parameters before Phase 2 locks the specification.

---

### Phase 2 — UX Storyboard, State Machine & Architecture Specification *(Pre-Code)*

- **Goal:** Produce the complete behavioral, visual, accessibility, and architectural blueprint so implementation is unambiguous and zero surprises occur during coding.
- **Detailed Work Breakdown:**
  - **Workstream 2.1 — Explicit Lifecycle State Machine Spec:**
    - Specify every lifecycle state (`Idle`, `Active`, `YieldingToUser`, `Paused`, `Tutorial`), allowed transitions, triggering events, timer behavior, sleep-assertion ownership, and error/recovery paths.
    - Guarantee no ad-hoc boolean flags control application lifecycle.
    - Define exact behavior when the optional Auto-Stop timer expires, when the user resumes from tray, or when a Windows session locks/unlocks.
  - **Workstream 2.2 — Taskbar-First Window & System Tray UX Spec:**
    - **Main window:** Clean, compact layout centered on one large, unmistakable **Start / Stop** primary button. Always communicate state using **color + icon + plain-English text** (never color alone).
    - **Minimize behavior:** Keeps the app visible on the main Windows Taskbar with an active/paused visual overlay badge and taskbar hover thumbnail toolbar buttons (`Start` / `Pause`).
    - **Close (`X`) behavior:** Hides the window to the System Tray while keeping protection running if active. On the first close, show a friendly, one-time plain-English tip explaining that the app is still available in the tray and how to choose `Quit` to close completely.
    - **System Tray icon:** Distinct icon states with plain-English tooltips (e.g., *Mouse Mover — Running* / *Mouse Mover — Stopped*). Left-click opens or focuses the main window; right-click opens a short menu (`Start` / `Pause`, `Open`, `Tutorial`, `Quit`).
    - **Single-instance rule:** Launching the shortcut while already running focuses the existing window instead of opening a duplicate instance.
  - **Workstream 2.3 — Interactive Spotlight Tutorial Storyboard:**
    - Optional gentle offer on first launch (always skippable in 1 click) and replayable at any time via the always-visible **Tutorial** button in the main window or the System Tray menu.
    - Replaying the tutorial never resets, overwrites, or loses saved user settings.
    - Live coach-mark tour that dims the background and spotlights real controls one at a time, featuring a short 1–2 sentence plain-English callout, step counter (`Step X of Y`), `Back`, `Next`, and `Skip` controls, and full keyboard support (`Enter` / `Space` to advance, `Esc` to exit):
      1. **Start & Stop (Hands-On Step):** The user clicks **Start** (or runs a safe live preview) and immediately observes the status change and gentle cursor nudge in action.
      2. **Timing & Auto-Stop:** Choosing friendly interval presets (e.g., *Every 1 minute*, *Every 3 minutes*, *Every 5 minutes*) and an optional Auto-Stop timer (*Stop after 1 hour*, *Stop after 2 hours*, *Stop after 4 hours*, *Never*).
      3. **Automatic Yielding:** How the app steps aside immediately whenever you move the mouse or type, and gently resumes once you pause.
      4. **Taskbar & System Tray Living:** How minimizing keeps the icon on the Taskbar with hover controls, and how closing (`X`) tucks it neatly into the System Tray.
      5. **Pinning for 1-Click Access:** A simple 1-step visual tip showing how to right-click the taskbar icon and choose **Pin to taskbar** (strictly user-initiated, zero OS hacks).
  - **Workstream 2.4 — Settings, Accessibility & Plain-English Copy Guide:**
    - Define the strongly typed settings schema with safe min/max validation and clamping rules, plus corrupted-file recovery messages.
    - Document Per-Monitor V2 High-DPI behavior, Windows Light/Dark theme adaptation, system font scaling, logical keyboard tab order, visible focus outlines, and UI Automation screen-reader names/descriptions.
    - Maintain an approved plain-English copy table explicitly avoiding technical jargon (no `SendInput`, `jiggle`, `ms`, `daemon`, `thread`, `hook`, `execution state`, or `registry` in user-facing text).
    - Confirm clean separation of concerns across `MouseMover.Core`, `MouseMover.Platform.Windows`, `MouseMover.App`, and `MouseMover.Core.Tests`.
- **Deliverables:**
  - `docs/ARCHITECTURE_AND_UX.md` (plus any agreed updates to `AGENTS.md`).
- **Exit Criteria — Gate B:**
  - User approves the full UX, tutorial storyboard, and state machine specification, and explicitly authorizes leaving `SPECIFICATION ONLY` mode to begin implementation.

---

### Phase 3 — Cross-Platform Core Engine & Deterministic Tests

- **Goal:** Build and thoroughly test all domain logic in a pure, platform-agnostic `.NET 8` library that compiles and passes tests identically on macOS, Linux, and Windows.
- **Detailed Work Breakdown:**
  - Scaffold solution layout (`MouseMover.Core` and `MouseMover.Core.Tests`) with strict nullable checking, implicit usings, locked package dependencies, shared formatting/analyzer rules, and zero Windows-only references.
  - Implement the explicit lifecycle finite state machine (`Idle`, `Active`, `YieldingToUser`, `Paused`, `Tutorial`).
  - Implement the natural-jitter movement scheduler using the approved Phase 1 parameters, self-input disambiguation window, and optional Auto-Stop countdown.
  - Implement the interactive tutorial step state machine with non-destructive snapshot/restore of user settings and safe replay support.
  - Implement validated, clamped settings storage logic (atomic temp-sibling write strategy and graceful recovery from missing, malformed, or unwritable files).
  - Write comprehensive deterministic xUnit tests using a fake clock and mocked platform interfaces covering every state transition, jitter bound, user-yield edge case, Auto-Stop expiration, clock wraparound handling, corrupted-file recovery, and full tutorial replay flow.
- **Deliverables:**
  - Tested `MouseMover.Core` and `MouseMover.Core.Tests` projects passing cleanly on macOS and ready for Windows CI.
- **Exit Criteria:** Zero warnings under strict compilation, all deterministic tests green, and verified zero Windows/UI/network dependencies in Core.

---

### Phase 4 — Minimal Auditable Windows Platform Layer

- **Goal:** Implement thin, easily auditable Windows adapters bridging Core interfaces to the strictly permitted Win32 APIs.
- **Detailed Work Breakdown:**
  - Relative micro-movement adapter strictly using `SendInput` with relative motion only.
  - Idle-time provider strictly using `GetLastInputInfo`, with safe 32-bit tick wraparound handling.
  - Power-assertion adapter strictly using `SetThreadExecutionState`, with guaranteed release on stop, pause, error, and shutdown.
  - Opt-in per-user Windows startup toggle (default off) scoped strictly to the current user profile (`HKCU`).
  - Atomic settings persistence under the user's local application data folder and privacy-safe, size-capped rolling log files (recording lifecycle events and plain errors only—never keystrokes, cursor coordinates over time, window titles, or user content).
  - Apply explicit `System32` library search path restrictions on every native import and confirm zero forbidden APIs (no hooks, no keyboard reading, no clipboard access, no screenshots, no window-title inspection, no child shells).
- **Deliverables:**
  - `MouseMover.Platform.Windows` project ready for integration and security inspection.
- **Exit Criteria:** Platform layer builds cleanly on Windows CI, passes a manual line-by-line review against `AGENTS.md` Section 7, and verifies basic movement/idle/sleep behavior on a Windows machine.

---

### Phase 5 — WPF Desktop UI, Taskbar/Tray Integration & Live Spotlight Tutorial

- **Goal:** Deliver a warm, accessible, unmistakably simple Windows 10/11 desktop app honoring every taskbar, tray, and tutorial requirement.
- **Detailed Work Breakdown:**
  - Build the WPF MVVM presentation layer connected cleanly to `MouseMover.Core`.
  - Implement the prominent Start/Stop control (color + icon + text), friendly interval and Auto-Stop selectors, opt-in *Start with Windows* toggle, plain-English error messages, and always-visible **Tutorial** button.
  - Wire Taskbar icon overlay state indicators, hover thumbnail toolbar `Start` / `Pause` buttons, System Tray icon/tooltips/context menu, minimize-to-taskbar behavior, close-to-tray behavior with one-time friendly tip, and single-instance focus activation.
  - Build the live interactive spotlight overlay highlighting real UI controls step by step, including the hands-on Start/preview step, visual taskbar-pinning tip, full keyboard controls, and non-destructive replay.
  - Verify Per-Monitor V2 High-DPI rendering, Windows Light/Dark themes, system font scaling, logical keyboard tab order, visible focus cues, and Windows Narrator / UI Automation labels on every interactive control.
- **Deliverables:**
  - `MouseMover.App` complete desktop application.
- **Exit Criteria:** All UI flows, taskbar/tray behaviors, accessibility checks, and interactive tutorial replay work smoothly on Windows 10 and Windows 11.

---

### Phase 6 — Zero-Prerequisite Per-User Installer & Automated CI/CD

- **Goal:** Package the app into a single, trusted, no-admin Windows installer with reproducible automated builds, testing, security checks, and checksums.
- **Detailed Work Breakdown:**
  - Configure self-contained Windows publishing so end users never need to install .NET or any extra runtime.
  - Build the per-user Inno Setup installer (`MouseMover-Setup.exe`) targeting the user's local programs directory with lowest privileges (zero UAC prompt).
  - Add Start Menu shortcut creation, optional Desktop shortcut, Windows Installed Apps registration, and a clean uninstaller that removes binaries, shortcuts, and any opt-in startup entry while offering to delete saved settings.
  - Set up automated GitHub Actions on `windows-latest` for every push, pull request, and release tag: locked dependency restore, build with warnings treated as errors, full deterministic test run, NuGet vulnerability audit, self-contained publish, installer generation, Authenticode signing hooks for release tags, and `SHA256SUMS.txt` generation.
- **Deliverables:**
  - `installer/MouseMover.iss`, automated CI/CD workflow, release artifact bundle (`MouseMover-Setup.exe` and `SHA256SUMS.txt`).
- **Exit Criteria:** Fresh non-admin Windows account can download and install with zero prerequisites and zero UAC prompts; CI pipeline passes every quality and vulnerability gate cleanly.

---

### Phase 7 — Real-World Teams Validation, Usability & Security Sign-Off

- **Goal:** Prove reliability, ease of use, and security on real Windows 10 and Windows 11 setups before calling the first release complete.
- **Detailed Work Breakdown:**
  - **Extended Teams Presence Matrix:** Test against both New Teams desktop and web clients across multi-hour sessions, background/minimized windows, system screen-sleep timers, multi-monitor DPI scaling differences, and frequent real-user interruptions.
  - **Self-Yield & Auto-Stop Verification:** Confirm immediate yielding whenever the user moves the mouse or types, no false self-yielding, crisp resume after idle, and reliable Auto-Stop shutoff and sleep-assertion release.
  - **First-Time Non-Technical User Walkthrough:** Validate the full journey end to end: download single file → install without admin prompt → complete interactive tutorial → pin to taskbar via tip → minimize to taskbar & use hover controls → close (`X`) to tray & read one-time tip → restore from tray → replay tutorial without losing settings → quit & clean uninstall.
  - **Final Security & Privacy Audit:** Verify every checklist item in [AGENTS.md](file:///Users/asafkedar/Documents/Coding%20projects/mouse%20mover/AGENTS.md) Sections 7 and 8 (zero network activity confirmed, `asInvoker` manifest verified, Win32 API audit, `System32` search paths, safe settings I/O, zero forced taskbar pinning, signed binaries & matching SHA-256 hash).
- **Deliverables:**
  - Completed validation report and v1.0 release sign-off.
- **Exit Criteria:** Every Teams scenario, usability walkthrough step, and security/privacy invariant passes with zero open blockers.

---

## 4. Key Risks & Mitigations

| Risk | Impact | Mitigation Plan |
| :--- | :--- | :--- |
| **Elevated foreground window blocks unprivileged input (UIPI)** | When an Administrator window is focused, standard `asInvoker` cursor nudges may not apply until focus leaves that window. | Document behavior clearly in Phase 1 (`docs/RESEARCH.md`) and surface plain-English expectations without ever sacrificing the no-admin `asInvoker` security guarantee. |
| **App mistakes its own cursor nudge for real user input** | The utility could falsely enter `YieldingToUser` and pause itself after nudging the cursor. | Design and deterministically test a self-input timestamp / expected-idle disambiguation window in Phase 1/2 and Phase 3. |
| **Windows 11 hides new tray icons in overflow menu** | Non-technical users might think the app disappeared after closing or minimizing. | Keep the app visible on the main Taskbar when minimized, display a friendly one-time tip on first close (`X`) to tray, and include a visual **Pin to taskbar** step in the tutorial. |
| **Robotic fixed-interval movement feels unnatural or disruptive** | Exact back-and-forth ticks at rigid intervals are less human-like and can occasionally bother hover menus. | Research randomized timing jitter and tiny, smooth micro-movements in Phase 1 and verify unobtrusiveness during Phase 7 live tests. |
| **SmartScreen warnings on unsigned installers** | Non-technical users may hesitate or be blocked from installing. | Integrate Authenticode code signing on release tags alongside published `SHA256SUMS.txt` integrity verification. |
| **Corrupted or unwritable settings file crashes the app** | App could fail to start or enter a tight timer loop. | Strictly validate and clamp every setting on load, perform atomic temp-sibling saves inside `%LOCALAPPDATA%\MouseMover\`, and fall back gracefully to safe defaults with a plain-English notice. |

---

## 5. Immediate Next Step

Once you review and approve this master plan, the next step is **Phase 1 — Research**: producing `docs/RESEARCH.md` covering Microsoft Teams idle detection, sleep vs. activity signals, natural randomized micro-motion vs. pattern heuristics, standard user-mode Windows API boundaries, self-input disambiguation, and Windows 10/11 taskbar/tray behavior—with **Gate A** review before moving to Phase 2.
