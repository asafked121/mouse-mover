# Phase 1 Research — Microsoft Teams Idle Detection & Natural Presence Mechanics

- **Status:** Complete — Awaiting **Gate A** Review
- **Date:** 2026-12-25
- **Phase:** Phase 1 (Research) → Gate A → Phase 2 (`docs/ARCHITECTURE_AND_UX.md`)
- **Code Gate:** **LOCKED** (Specification & Research Only — no source code or project files)

> [!IMPORTANT]
> This report synthesizes findings across all six Phase 1 workstreams defined in [PLAN.md](../PLAN.md) and [Decision 004](../memory/decisions/004-teams-presence-research-plan.md). All recommendations remain **100% offline**, **`asInvoker` (no admin)**, and strictly limited to the three permitted Win32 APIs in [AGENTS.md §7.3](../AGENTS.md): `SendInput`, `GetLastInputInfo`, and `SetThreadExecutionState`.

---

## Executive Summary & Gate A Sign-Off Checklist

Microsoft Teams flips a user from **Available** to **Away** after **5 minutes (300 seconds)** of inactivity by default, with no user or admin setting to extend that threshold. Because `SetThreadExecutionState` (Windows Power Management) **does not** reset `GetLastInputInfo` (Windows Physical Input), keeping both the PC awake and Teams green requires **two separate mechanisms** working together while `Active`—and cleanly released when paused, stopped, or yielding.

### Gate A Decisions Ready for Approval

| # | Open Question (from `memory/INDEX.md`) | Recommended Answer | Status |
| :--- | :--- | :--- | :--- |
| **1** | Teams idle thresholds & signal sources | Teams desktop (WebView2) & web flip to **Away** after **5 min (300 s)** of inactivity (or immediately on screen lock/sleep). Keeping Teams green requires updating OS input idle time via relative `SendInput` **well under 300 s**, plus `SetThreadExecutionState` to prevent sleep/lock. | Pending Gate A |
| **2** | Randomized timing jitter & micro-motion pattern | Use **randomized jitter** around the chosen preset + a **balanced tiny relative round-trip** (`+1 px, 0` → `-1 px, 0`, 40–80 ms apart, returning to the exact resting pixel). **Replace "Every 5 minutes" with "Every 4 minutes"** (`200–255 s`) so jitter never crosses Teams' 300 s threshold. Use a gentle visible preview (`~5 px` round-trip) **only** during the interactive Tutorial hands-on step. | Pending Gate A |
| **3** | Self-input vs. real-user input disambiguation | **Hook-free tick-capture window:** before nudging, require idle ≥ `15 s`; execute nudge inside `≤ 100 ms`; capture `lastSelfInputTick` immediately after; ignore tick drift during a `500 ms` absorption guard; on subsequent `1–2 s` polls, any new tick change triggers immediate `YieldingToUser`. | Pending Gate A |
| **4** | UIPI limitations under `asInvoker` | Accept the standard-user boundary (no UAC elevation, no kernel drivers). If an Administrator window is focused, `SendInput` is blocked by UIPI while `SetThreadExecutionState` keeps the PC awake. Explain this calmly in plain English (in help/FAQ & tooltip note) without alarming users or requesting admin rights. | Pending Gate A |
| **5** | Close-to-Tray & Windows 11 tray overflow copy | Use built-in `System.Windows.Forms.NotifyIcon` (zero 3rd-party NuGet deps) + WPF `TaskbarItemInfo` (`Start`/`Pause` thumbnail buttons, max 7 shell limit). Ship plain-English copy for the one-time Close-to-Tray (`X`) tip, Windows 11 chevron (`^`) note, and 1-step visual **Pin to taskbar** tutorial tip (see Section 6). | Pending Gate A |

---

## 1. Microsoft Teams Presence & OS Idle Signals (Workstream 1.1)

### 1.1 The 5-Minute Default Threshold
- **Timeout:** Microsoft Teams (New Teams desktop and web) shifts presence from **Available** to **Away** after **5 minutes (~300,000 ms)** without qualifying user input.
- **Not configurable:** Neither end users nor Microsoft 365 tenant admins have a native setting to extend or disable this 5-minute threshold.
- **Immediate triggers:** Locking Windows (`Win + L`), triggering the lock screen via group policy, or entering sleep/standby immediately moves presence to **Away** or **Offline** regardless of the 5-minute counter.

### 1.2 New Teams Desktop (WebView2) vs. Web Teams
| Client | Underlying Runtime | How Idle / Presence Is Determined | Background / Minimized Behavior |
| :--- | :--- | :--- | :--- |
| **New Teams (Desktop)** | Microsoft Edge **WebView2** (Chromium wrapper) | Evaluates OS session/input activity, Chromium engagement signals, active calls/messages, and Windows lock/sleep session notifications (`WTSSessionNotification`). | Chromium aggressively throttles timers and occluded renderer processes when minimized; OS-level input resets remain the safest way to keep idle time fresh across the session. |
| **Web Teams (`teams.microsoft.com`)** | Edge / Chrome (Chromium) | Uses the W3C **Idle Detection API** (`IdleDetector`) when *"Keep my current status when I'm active outside of Teams"* is enabled in *Settings → Notifications and activity → Presence* (requires browser permission). | Subject to browser tab throttling when minimized or occluded, and strictly dependent on OS-level idle signals once the user leaves the browser tab. |

### 1.3 Practical Implications for Mouse Mover
1. **Must beat 300 s with margin:** Any movement schedule aimed at keeping Teams **Available** should reliably trigger **strictly before 5 minutes** elapse—accounting for timer jitter, OS wake latency, and Teams' own polling cadence.
2. **Prevent screen lock too:** If corporate power settings turn off the display or lock the screen after e.g. 5–10 minutes of inactivity, Teams immediately goes **Away**. Keeping the display/system awake (`SetThreadExecutionState`) prevents automatic idle-triggered sleep/lock where policy allows.
3. **Manual lock overrides everything:** When a user intentionally presses `Win + L`, Windows locks the session; Mouse Mover will **not** attempt to defeat or bypass the lock screen.

---

## 2. Sleep Prevention vs. Activity Reset (Workstream 1.2)

Windows separates **power management** from **user input tracking** into two completely independent subsystems. This is a critical design fact verified in Microsoft Learn documentation:

| Mechanism | Win32 API | Windows Subsystem | Resets Sleep / Display-Off Timer? | Resets `GetLastInputInfo`? | Keeps Teams `Available`? |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Power Assertion** | `SetThreadExecutionState` (`ES_CONTINUOUS \| ES_DISPLAY_REQUIRED \| ES_SYSTEM_REQUIRED`) | Power Management | **Yes** (while held, unless overridden by hard policy/manual lock) | **No** (leaves input idle clock untouched) | **No** (by itself) |
| **Relative Micro-Move** | `SendInput` (`MOUSEEVENTF_MOVE`) | User Input Stream | Indirectly (as a side effect of input) | **Yes** (updates `dwTime` to current tick count) | **Yes** (while unlocked & equal/lower integrity foreground window) |

### Design Consequences
- **Both are required while `Active`:**
  - `SetThreadExecutionState(ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED)` reliably tells Windows not to dim the display or sleep the machine.
  - Periodic relative `SendInput` nudges reset the OS user-input idle timer so Teams (and W3C `IdleDetector`) continue seeing an active session.
- **Clean release is mandatory:** Whenever the state machine leaves `Active` (transitioning to `Idle`, `Paused`, `Tutorial` after preview, Auto-Stop expiration, error, or app exit), it **must** call `SetThreadExecutionState(ES_CONTINUOUS)` to clear the assertion so the user's normal power savings resume immediately.
- **Corporate GPO / Power Plan caveat:** Group Policy rules enforcing forced screen lock after inactivity (or Modern Standby / battery-saver background throttling) may override `ES_DISPLAY_REQUIRED` on managed corporate devices. The app must handle this gracefully without elevated privileges or hacks.

---

## 3. Natural Timing Jitter & Micro-Motion Trade-Offs (Workstream 1.3)

### 3.1 Comparison of Movement Strategies

| Strategy | Timing Pattern | Cursor Motion | Resets `GetLastInputInfo`? | Hover Tooltip / Drag / Video Impact | Visual Confirmation in Tutorial | Human-Like / Unobtrusive |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Option A: Zero-delta input** | Fixed or jittered | `dx = 0, dy = 0` (`MOUSEEVENTF_MOVE`) | **Yes** on Windows 10/11 | Zero impact | **None** (invisible cursor) | Invisible, but some delta-checking apps/heuristics ignore 0-pixel moves |
| **Option B: Rigid fixed `+1 / -1 px`** | Exact interval (e.g., every 180.0 s) | `+1 px`, immediately `-1 px` | **Yes** | Minimal (returns to exact pixel) | Barely noticeable | Predictable, robotic cadence |
| **Option C: Jittered tiny round-trip *(Recommended)*** | **Randomized jitter** around user preset | Small balanced relative round-trip (`+1, 0` → `-1, 0` or alternating axis, `40–80 ms` pause between legs, net delta = `0, 0`) | **Yes** | Negligible (stays within 1 px, returns to exact resting position) | Dedicated gentle preview (`~5 px` round-trip) **only** in Tutorial step | **Best balance:** natural cadence, exact resting position, zero workflow disruption |

### 3.2 Recommended Default Parameters (for Gate A Sign-Off)

#### Interval Presets & Jitter Ranges
> [!WARNING]
> **Key Finding:** Because Teams flips to **Away** at **5 minutes (300 s)**, an *"Every 5 minutes"* preset (especially with upward jitter) risks letting Teams occasionally show **Away**. We recommend replacing *"Every 5 minutes"* with **"Every 4 minutes"** (`200–255 s`)—or keeping *"Every 5 minutes"* only with an explicit note in the UI. See Section 7 for the proposed `AGENTS.md` clarification.

| User-Facing Preset Label | Nominal | Randomized Jitter Window | Safe Under Teams' 300 s Threshold? | Default? |
| :--- | :--- | :--- | :--- | :--- |
| *Every 1 minute* | 60 s | **45 – 75 s** | Yes (wide margin) | No |
| *Every 3 minutes* | 180 s | **140 – 210 s** | Yes (≥ 90 s margin) | **Yes (Recommended)** |
| *Every 4 minutes* | 240 s | **200 – 255 s** | Yes (≥ 45 s margin) | No |

#### Micro-Motion & Timing Parameters
- **Normal active nudge:** Two relative `SendInput` events (`MOUSEEVENTF_MOVE`) with net zero displacement:
  - Alternate axis gently between horizontal (`+1, 0` then `-1, 0`) and vertical (`0, +1` then `0, -1`), or random sign (`±1 px`).
  - Short inter-step delay of **40–80 ms** so the round-trip completes smoothly well under `100 ms` without jittering tooltips or interfering with full-screen video controls.
  - Because net displacement is `(0, 0)`, the cursor always returns to its exact resting pixel—zero drift over multi-hour sessions.
- **Tutorial live preview nudge:** When the user clicks the hands-on step in the interactive tutorial, perform a single gentle, visible **~5 px round-trip** (small smooth steps out and back over ~250 ms) so a non-technical user immediately *sees* it working without throwing their cursor across the screen.
- **Auto-Stop timer presets:** *Stop after 1 hour*, *Stop after 2 hours*, *Stop after 4 hours*, *Never* (recommended default: *Never*, so users stay protected until they click **Stop** or pick a timer).
- **Idle-yield grace window (`YieldGracePeriod`):** **15 seconds**. If the user touched the mouse or keyboard within the last 15 s, skip the nudge and remain/enter `YieldingToUser`.

### 3.3 Disruption Check
- **Reading / PDFs / documents:** Net `0 px` change; zero scroll or selection disruption.
- **Hover tooltips & menus:** `1 px` deviation for ~40–80 ms does not exit normal UI hit boxes.
- **Drag-and-drop / drawing / gaming:** Because the app checks `GetLastInputInfo` before acting and yields for `15 s` after any real user input, it **never** nudges while the user is actively moving, clicking, dragging, or typing.
- **Full-screen video / presentations:** Does not send keystrokes, mouse clicks, or large jumps. (In Phase 7 we will verify on real PowerPoint/video players whether a `1 px` move briefly surfaces playback controls and fine-tune if needed.)

---

## 4. Standard User-Mode API Boundaries & OS Behavior (Workstream 1.4)

### 4.1 Injected Input Metadata (`LLMHF_INJECTED`)
- Any input synthesized via standard Win32 user-mode `SendInput` automatically carries the **`LLMHF_INJECTED`** flag when observed by low-level mouse hooks (`WH_MOUSE_LL`).
- **Our stance:** We intentionally **do not** attempt to hide or strip this flag. Doing so requires kernel-mode drivers, undocumented APIs, or hardware-spoofing layers—all of which violate [AGENTS.md §7](../AGENTS.md), trigger antivirus/EDR flags, and break zero-admin installation.

### 4.2 User Interface Privilege Isolation (UIPI) Under `asInvoker`
- Because our manifest specifies `requestedExecutionLevel level="asInvoker"`, the process runs at **medium integrity** (standard user).
- **Windows security boundary:** UIPI prevents medium-integrity processes from injecting `SendInput` events into **high-integrity (Administrator)** foreground windows (e.g., an elevated Command Prompt, Task Manager, or installer UAC dialog).
- **What still works:** `SetThreadExecutionState` continues preventing sleep and display timeout even while an elevated window is focused. Once focus returns to any normal user window (browser, Teams, Word, desktop), `SendInput` resumes affecting the input stream normally.
- **No elevation compromise:** We **never** request `requireAdministrator` or UAC prompts just to push past UIPI. Instead, we document this clearly in plain English (e.g., *"If an administrator window is open in front, gentle nudges wait until you click back to a regular app."*).

### 4.3 32-Bit Tick Count Wraparound in `GetLastInputInfo`
- `LASTINPUTINFO.dwTime` is a 32-bit unsigned millisecond counter (from `GetTickCount`), which wraps around to `0` approximately every **49.7 days** of continuous uptime.
- **Required implementation rule (Phase 3 & 4):** Compute elapsed idle milliseconds strictly with unsigned modular subtraction:
  ```csharp
  uint elapsedMs = unchecked((uint)Environment.TickCount - lastInputTick);
  ```
- Using signed subtraction or naive `>` comparisons breaks after 24.9 / 49.7 days of uptime. Phase 3 unit tests with a fake `IClock` will explicitly verify wraparound across `uint.MaxValue → 0`.

---

## 5. Self-Input vs. Real-User Input Disambiguation (Workstream 1.5)

### 5.1 Challenge
Because `SendInput` updates `GetLastInputInfo().dwTime`, a naive app that checks *"did `dwTime` change since last poll?"* would mistake its **own** cursor nudge for real user movement and falsely enter `YieldingToUser` every single cycle—defeating itself.

### 5.2 Deterministic, Hook-Free Algorithm (Zero Forbidden APIs)

This algorithm uses **only** `IClock` + `IIdleTimeProvider` (`GetLastInputInfo`)—no global hooks (`SetWindowsHookEx`) and no cursor-history tracking:

```mermaid
flowchart TD
    A["Scheduler fires (after jittered wait)"] --> B{"User idle >= YieldGracePeriod (15 s)?"}
    B -- "No (user active)" --> Y["Transition to YieldingToUser"]
    B -- "Yes" --> C["Perform tiny round-trip nudge (<= 100 ms)"]
    C --> D["Capture lastSelfInputTick = GetLastInputTick()"]
    D --> E["Start AbsorptionGuard (500 ms)"]
    E --> F["Poll every 1-2 s"]
    F --> G{"Inside AbsorptionGuard?"}
    G -- "Yes" --> F
    G -- "No" --> H{"currentTick != lastSelfInputTick?"}
    H -- "Yes (real user input!)" --> Y
    H -- "No (still only our nudge)" --> I{"Next scheduled nudge due?"}
    I -- "No" --> F
    I -- "Yes" --> B
    Y --> J["Wait until idle >= YieldGracePeriod (15 s)"]
    J --> K["Return to Active & schedule next jittered nudge"]
```

### 5.3 Why These Timing Constants Work
- **Pre-nudge check (`YieldGracePeriod = 15 s`):** Guarantees we never nudge while a human is pausing briefly between sentences or hovering to click.
- **Bounded nudge window (`≤ 100 ms`):** The `+1 / -1 px` round-trip finishes quickly so the cursor isn't left mid-step.
- **Post-nudge `AbsorptionGuard` (`500 ms`):** Absorbs Windows' ~15.6 ms system timer tick resolution and ensures both legs of the round-trip settle before sampling `lastSelfInputTick` as the baseline for real-user detection.
- **Polling cadence (`1–2 s`):** Low CPU overhead (near 0%) while still yielding promptly the moment the user touches the mouse or keyboard.
- **Edge case — user moves *during* the 100 ms nudge:** On the very next poll after `500 ms`, if the user continues moving or typing, `currentTick` immediately diverges from `lastSelfInputTick` and the app transitions to `YieldingToUser`. (The tiny 1 px move has zero noticeable effect on an active user's drag/move.)
- **Fully deterministic tests:** In `MouseMover.Core.Tests`, a fake `IClock` and fake `IIdleTimeProvider` can step through exact milliseconds, simulate wraparound, inject real user ticks inside/after the guard window, and assert exact state transitions with zero flakiness.

---

## 6. Windows 10/11 Taskbar & System Tray UX Realities (Workstream 1.6)

### 6.1 Windows 11 Hidden Tray Overflow (`^` Chevron)
- Starting with Windows 11 (and enforced even more tightly since 22H2), newly installed apps have their System Tray (`NotifyIcon`) icons **hidden behind the overflow chevron (`^`) by default** until the user manually toggles them visible in *Settings → Personalization → Taskbar → Other system tray icons* (formerly *Taskbar corner overflow*).
- Legacy Win32 toolbar-enumeration tricks (`TB_BUTTONCOUNT`) are restricted/broken on modern Windows 11, and forcing tray visibility or taskbar pinning via undocumented registry/COM/XML edits is **strictly forbidden** by [AGENTS.md §4 & §7.3](../AGENTS.md).
- **Our UX mitigation (zero hacks):**
  1. **Minimize keeps the app on the main Taskbar**—it never disappears into the tray overflow on minimize.
  2. **Close (`X`) hides to the System Tray** while protection continues—and shows a **one-time friendly plain-English tip** telling the user where to find it (including checking the `^` arrow on Windows 11) and how to **Quit**.
  3. **Tutorial Step 5** teaches the user-initiated **right-click taskbar icon → Pin to taskbar** flow in one visual step.

### 6.2 WPF Taskbar & System Tray Implementation Choice
- **Taskbar button & thumbnail hover controls:** WPF natively provides `TaskbarItemInfo` and `ThumbButtonInfo`:
  - Supports active/paused overlay icon badges directly on the taskbar button.
  - Windows enforces a **hard maximum of 7 thumbnail toolbar buttons**. We only need **1 toggle button** (`Start` / `Pause`) or **2 crisp buttons** (`Start` and `Pause`)—comfortably within OS limits.
- **System Tray icon (`NotifyIcon`):** WPF has **no built-in `NotifyIcon` class**. Two options exist:
  1. **Built-in `System.Windows.Forms.NotifyIcon`** (enabled via `<UseWindowsForms>true</UseWindowsForms>` in `MouseMover.App.csproj` only — **zero third-party NuGet dependencies**, fully aligned with [AGENTS.md §7.6](../AGENTS.md) supply-chain minimization).
  2. Third-party wrapper (`H.NotifyIcon.Wpf` / `Hardcodet.NotifyIcon.Wpf`) — adds an external dependency for custom WPF-styled context menus that we don't strictly need for a simple 4-item plain-English menu (`Start`/`Pause`, `Open`, `Tutorial`, `Quit`).
- **Recommendation:** Use built-in **`System.Windows.Forms.NotifyIcon`** (with a clean `IDisposable` tray service wrapper inside `MouseMover.App` and high-DPI icon sizing) to keep third-party NuGet count at **zero** in the shipping app.

### 6.3 Proposed Plain-English Copy (No Jargon)
All copy below avoids banned terms (`SendInput`, `jiggle`, `ms`, `daemon`, `thread`, `hook`, `execution state`, `registry`):

- **One-time Close-to-Tray (`X`) tip** *(shown once on first close; persisted as `HasSeenCloseToTrayTip`)*:
  > **Mouse Mover is still running in the corner**
  > Closing this window tucks it into your system tray so your computer stays awake. Look near the clock (or click the **^** arrow) to bring it back, or right-click its icon and choose **Quit** to close completely.
  *(If stopped when closed: replace "is still running" / "so your computer stays awake" with "is tucked away in the corner" / "ready whenever you need it".)*

- **Windows 11 Tray Overflow hint** *(inside Tutorial Step 4)*:
  > **Tip:** On Windows 11, new icons sometimes hide behind the little **^** arrow near the clock. You can drag Mouse Mover out onto the bar so it's always easy to spot.

- **1-Step Pin to Taskbar visual tip** *(inside Tutorial Step 5)*:
  > **Keep it one click away**
  > Right-click the Mouse Mover icon on your taskbar and choose **Pin to taskbar**. That way it's always right where you expect it.

- **Elevated-window (UIPI) plain-English note** *(FAQ / subtle help text, not an alarming popup)*:
  > If you're working inside an administrator window, Mouse Mover still keeps your computer awake—and gentle cursor nudges pick right back up as soon as you switch back to a regular app.

---

## 7. Proposed Minor Clarifications to `AGENTS.md` (Pending Gate A Approval)

*No edits have been made to [AGENTS.md](../AGENTS.md) yet.* If approved at Gate A, the following small clarifications can be folded into `AGENTS.md` alongside Phase 2:

1. **Interval presets (Section 5):** Update example presets from *"Every 1 minute", "Every 3 minutes", "Every 5 minutes"* to *"Every 1 minute", "Every 3 minutes" (default), "Every 4 minutes"* so randomized jitter stays safely below Microsoft Teams' 5-minute `Away` threshold.
2. **Tray icon approach (Section 2.1 / 4):** Note preference for built-in `System.Windows.Forms.NotifyIcon` inside `MouseMover.App` (zero third-party NuGet dependencies) alongside native WPF `TaskbarItemInfo`.

---

## 8. Sources & References

- Microsoft Learn — *`SetThreadExecutionState` function*: <https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setthreadexecutionstate>
- Microsoft Learn — *`GetLastInputInfo` function & `LASTINPUTINFO` structure*: <https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getlastinputinfo>
- Microsoft Learn — *`SendInput` function (UIPI & integrity-level note)*: <https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput>
- Microsoft Learn — *Application manifests (`requestedExecutionLevel` / `asInvoker`)*: <https://learn.microsoft.com/en-us/windows/win32/sbscs/application-manifests>
- Microsoft Learn — *WPF `TaskbarItemInfo` / `ThumbButtonInfo`*: <https://learn.microsoft.com/en-us/dotnet/api/system.windows.shell.taskbariteminfo>
- Microsoft Support — *Microsoft Teams Presence settings (web Idle Detection)*: <https://support.microsoft.com/en-us/office/user-presence-in-teams>
- Chrome for Developers — *W3C Idle Detection API*: <https://developer.chrome.com/docs/capabilities/web-apis/idle-detection>
- Chromium Docs — *Background timer throttling & occluded windows*: <https://www.chromium.org/developers/design-documents/>

---

## Related

- [PLAN.md](../PLAN.md)
- [AGENTS.md](../AGENTS.md)
- [README.md](../README.md)
- [Memory Index](../memory/INDEX.md)
- [Timeline](../memory/timeline.md)
- [Decision 004 — Teams Presence Research Plan](../memory/decisions/004-teams-presence-research-plan.md)
- [Concept — Teams Idle & Sleep Mechanics](../memory/concepts/teams-idle-and-sleep-mechanics.md)
- [Concept — Natural Motion & Self-Input Disambiguation](../memory/concepts/natural-motion-and-self-input-disambiguation.md)
- [Concept — Windows UIPI & Taskbar/Tray Realities](../memory/concepts/windows-uipi-and-taskbar-tray-realities.md)
