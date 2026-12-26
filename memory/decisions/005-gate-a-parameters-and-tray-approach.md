# Decision 005 — Gate A Parameters & Tray Implementation Approach

- **Status:** Active (Approved at Gate A)
- **Date:** 2026-12-25
- **Phase:** Phase 1 → Phase 2 Transition

## Context

Following [docs/RESEARCH.md](../../docs/RESEARCH.md) (Phase 1), the project needed to lock movement/timing parameters, self-input disambiguation, UIPI handling, and the WPF System Tray implementation before authoring the Phase 2 architecture and UX specification. The user approved advancing to Phase 2 with the Gate A recommendations.

## Decision

1. **Dual keep-awake mechanism:** While `Active`, pair `SetThreadExecutionState` (`ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED`) for sleep/display prevention with periodic relative `SendInput` (`MOUSEEVENTF_MOVE`) to reset `GetLastInputInfo` and keep Microsoft Teams **Available** under its non-configurable 5-minute (300 s) `Away` timeout. Cleanly release the power assertion whenever inactive.
2. **Interval presets & natural jitter:** Replace *"Every 5 minutes"* with **"Every 4 minutes"** so randomized jitter never crosses Teams' 300 s timeout:
   - *Every 1 minute* → `45–75 s`
   - *Every 3 minutes (Recommended default)* → `140–210 s`
   - *Every 4 minutes* → `200–255 s`
3. **Micro-motion pattern:** Balanced alternating relative round-trip (`±1 px`, `40–80 ms` between legs, net zero drift). Reserve a gentle visible `~5 px` round-trip preview **exclusively** for the interactive Tutorial hands-on step.
4. **Hook-free self-input disambiguation:** `YieldGracePeriod = 15 s`, nudge window `≤ 100 ms`, `AbsorptionGuard = 500 ms`, polling every `1–2 s`, and unsigned 32-bit modular arithmetic for `GetLastInputInfo.dwTime` wraparound (~49.7 days).
5. **UIPI under `asInvoker`:** Preserve strict zero-admin `asInvoker` privilege with zero elevation/UAC bypasses. Document calmly in plain English that sleep prevention stays active when an Administrator window is focused and nudges resume on returning to a standard window.
6. **System Tray implementation:** Use built-in `System.Windows.Forms.NotifyIcon` inside `MouseMover.App` (`<UseWindowsForms>true</UseWindowsForms>`) alongside native WPF `TaskbarItemInfo`—keeping **zero third-party NuGet dependencies** in the shipping app.

## Rationale & Trade-offs

- Replacing *"Every 5 minutes"* with *"Every 4 minutes"* prevents flaky Teams `Away` flips caused by upward jitter near the 300 s threshold.
- Using built-in `NotifyIcon` keeps the supply-chain attack surface minimal and aligns with [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md).
- Two minor matching clarifications were applied to [AGENTS.md](../../AGENTS.md) (§2.1 and §5) without lifting the `SPECIFICATION ONLY` gate.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [docs/RESEARCH.md](../../docs/RESEARCH.md)
- [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md)
- [002 — Taskbar, System Tray & UX Design](002-taskbar-tray-and-ux.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [004 — Teams Presence Research Plan](004-teams-presence-research-plan.md)
- [Teams Idle & Sleep Mechanics](../concepts/teams-idle-and-sleep-mechanics.md)
- [Natural Motion & Self-Input Disambiguation](../concepts/natural-motion-and-self-input-disambiguation.md)
- [Windows UIPI & Taskbar/Tray Realities](../concepts/windows-uipi-and-taskbar-tray-realities.md)
- [AGENTS.md](../../AGENTS.md)