# Concept — Teams Idle & Sleep Mechanics

- **Last Updated:** 2026-12-25
- **Source Report:** [docs/RESEARCH.md](../../docs/RESEARCH.md)

## Summary

Microsoft Teams switches presence from **Available** to **Away** after **5 minutes (300 s)** of inactivity by default, with no native setting to change or disable that timeout. Windows separates power management from physical user input tracking, so keeping the PC awake and keeping Teams green require two independent mechanisms.

## Key Facts

- **Teams idle timeout:** ~5 minutes (300,000 ms) for both New Teams desktop (WebView2/Chromium) and web Teams (`teams.microsoft.com` with W3C `IdleDetector`).
- **Immediate Away/Offline:** Locking the screen (`Win + L`) or entering sleep/standby switches status immediately regardless of the timer.
- **Background throttling:** Chromium/WebView2 throttles timers in minimized or occluded windows, making OS-level input idle resets the most dependable signal.
- **Two separate Windows subsystems:**
  - `SetThreadExecutionState` (`ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED`) keeps the display and system awake—it **does not** reset `GetLastInputInfo`.
  - Relative `SendInput` (`MOUSEEVENTF_MOVE`) updates the OS input idle timer (`GetLastInputInfo().dwTime`) so Teams stays **Available**.
- **Clean release:** Call `SetThreadExecutionState(ES_CONTINUOUS)` whenever leaving `Active` (pause, stop, Auto-Stop, error, or shutdown) so normal power savings resume.
- **Corporate policy / manual lock:** Forced GPO screen-lock rules and manual `Win + L` override `ES_DISPLAY_REQUIRED`; the app never attempts to bypass them.

## Related

- [docs/RESEARCH.md](../../docs/RESEARCH.md)
- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [Decision 004 — Teams Presence Research Plan](../decisions/004-teams-presence-research-plan.md)
- [Natural Motion & Self-Input Disambiguation](natural-motion-and-self-input-disambiguation.md)
- [Windows UIPI & Taskbar/Tray Realities](windows-uipi-and-taskbar-tray-realities.md)
