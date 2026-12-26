# Concept — Natural Motion & Self-Input Disambiguation

- **Last Updated:** 2026-12-25
- **Source Report:** [docs/RESEARCH.md](../../docs/RESEARCH.md)

## Summary

To keep Teams **Available** without feeling robotic, disrupting the user, or installing global hooks, Mouse Mover pairs **randomized timing jitter** (always safely under Teams' 300 s threshold) with a **balanced 1 px relative round-trip** and a **deterministic tick-capture disambiguation algorithm**.

## Recommended Parameters (Pending Gate A)

- **Interval presets & jitter windows:**
  - *Every 1 minute* → `45–75 s`
  - *Every 3 minutes (Recommended default)* → `140–210 s`
  - *Every 4 minutes* → `200–255 s` *(proposed replacement for "Every 5 minutes" so jitter never crosses Teams' 300 s Away timeout)*
- **Normal micro-motion:** Balanced relative round-trip (`+1, 0` → `-1, 0` or alternating axis) with `40–80 ms` between legs; net delta is always `(0, 0)` (zero cursor drift).
- **Tutorial live preview:** Gentle visible `~5 px` round-trip (~250 ms) **only** during the interactive Tutorial hands-on step.
- **Auto-Stop presets:** *1 hour*, *2 hours*, *4 hours*, *Never* (default: *Never*).
- **Idle-yield grace period:** `15 s`.

## Hook-Free Self-Input Disambiguation

1. Before nudging, confirm elapsed idle time ≥ `YieldGracePeriod` (`15 s`); otherwise transition to `YieldingToUser`.
2. Execute the round-trip micro-motion inside `≤ 100 ms`.
3. Immediately record `lastSelfInputTick = GetLastInputTick()` and start a `500 ms` **AbsorptionGuard** (covers ~15.6 ms OS timer granularity and both legs of the nudge).
4. Poll every `1–2 s`. Once past the guard, if `currentTick != lastSelfInputTick`, real user input occurred → immediately enter `YieldingToUser` until idle again for `15 s`.
5. **32-bit wraparound safety:** Always compute elapsed time with `unchecked((uint)Environment.TickCount - lastInputTick)` to handle the ~49.7-day rollover cleanly.

## Related

- [docs/RESEARCH.md](../../docs/RESEARCH.md)
- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [Decision 001 — Tech Stack & Clean Architecture](../decisions/001-tech-stack-and-clean-architecture.md)
- [Decision 004 — Teams Presence Research Plan](../decisions/004-teams-presence-research-plan.md)
- [Teams Idle & Sleep Mechanics](teams-idle-and-sleep-mechanics.md)
- [Windows UIPI & Taskbar/Tray Realities](windows-uipi-and-taskbar-tray-realities.md)
