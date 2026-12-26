# Decision 004 — Teams Presence Research Plan

- **Status:** Completed (Gate A Approved)
- **Date:** 2026-12-25
- **Phase:** Phase 1 Complete — Gate A Approved → Phase 2

## Context

The app aims to keep Microsoft Teams showing **Available** and prevent the PC from sleeping without resorting to intrusive movements, brittle hacks, or forbidden APIs. Rather than guessing movement intervals, jitter ranges, or self-input detection logic before coding, the project gates Phase 2 specification on factual Phase 1 research.

## Decision

Conduct **Phase 1 — Research** and document findings in `docs/RESEARCH.md` (with linked concept notes in `memory/concepts/`) before locking parameters at **Gate A**. Cover:

1. **Teams presence & OS idle signals:** How New Teams (WebView2), classic/web Teams, and the Windows shell detect idle time and transition from `Available` to `Away` (including background/minimized windows and screen lock).
2. **Sleep prevention vs. activity reset:** Exact interaction between `SetThreadExecutionState` and relative `SendInput` movement under corporate power plans.
3. **Natural timing & micro-motion vs. rigid patterns:** Compare fixed `+1 px` / `-1 px` ticks against randomized human-like jitter and tiny smooth micro-movements returning to rest, ensuring zero disruption to reading, clicking, hover tooltips, drag-and-drop, or video playback.
4. **Standard user-mode API boundaries:** Document OS-level injected-input metadata and UIPI behavior when an elevated window is focused under `asInvoker`.
5. **Self-input vs. real-user input disambiguation:** Design a deterministic strategy so the app never falsely enters `YieldingToUser` because of its own cursor nudge.
6. **Windows 10/11 taskbar & tray overflow realities:** Confirm exact tray overflow behavior and user-assisted **Pin to taskbar** guidance.

## Rationale & Trade-offs

- Separating research (**Gate A**) from detailed design (**Gate B**) prevents premature hardcoding of fragile parameters and keeps security invariants intact from the start.
- Phase 1 findings may propose small clarifications to [AGENTS.md](../../AGENTS.md) if approved by the user.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [docs/RESEARCH.md](../../docs/RESEARCH.md)
- [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md)
- [005 — Gate A Parameters & Tray Approach](005-gate-a-parameters-and-tray-approach.md)
- [Concept — Teams Idle & Sleep Mechanics](../concepts/teams-idle-and-sleep-mechanics.md)
- [Concept — Natural Motion & Self-Input Disambiguation](../concepts/natural-motion-and-self-input-disambiguation.md)
- [Concept — Windows UIPI & Taskbar/Tray Realities](../concepts/windows-uipi-and-taskbar-tray-realities.md)
- [002 — Taskbar, System Tray & UX Design](002-taskbar-tray-and-ux.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [PLAN.md](../../PLAN.md)
