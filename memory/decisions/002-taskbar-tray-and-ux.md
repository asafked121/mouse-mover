# Decision 002 — Taskbar, System Tray & UX Design

- **Status:** Active
- **Date:** 2026-12-25
- **Phase:** Phase 0 (Specification & Planning)

## Context

The app must be usable by completely non-technical people who should be able to install it, find it immediately on their Windows taskbar, never feel confused or "lost" when Windows 11 hides system tray icons, and learn everything through a built-in interactive tutorial.

## Decision

1. **Taskbar-first minimize behavior:** Minimizing keeps the app visible on the main Windows Taskbar with an active/paused visual overlay badge and taskbar hover thumbnail toolbar controls (`Start` / `Pause`).
2. **Close (`X`) hides to System Tray:** Closing the window hides it cleanly to the System Tray (keeping protection running if active). On the first close, show a friendly, one-time plain-English tip explaining that the app is still available in the tray and how to choose `Quit` to close completely.
3. **System Tray icon & menu:** Clear active vs. idle/paused icon states, plain-English tooltips, left-click to open/focus, and a short right-click menu (`Start` / `Pause`, `Open`, `Tutorial`, `Quit`).
4. **Single-instance activation:** Launching the shortcut while already running focuses the existing window rather than opening a duplicate instance.
5. **No forced taskbar pinning:** Never use undocumented registry edits, Shell COM hacks, or layout XML injection to force-pin the app. Instead, provide a simple 1-step visual tip in the tutorial showing users how to **right-click the taskbar icon → Pin to taskbar**.
6. **Opt-in auto-start:** Provide a *"Start with Windows"* toggle defaulting to **off**, backed strictly by per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
7. **Radical simplicity & accessibility:** Plain, jargon-free English (no `SendInput`, `jiggle`, `ms`, `daemon`, `thread`, `hook`, `execution state`, or `registry`), one prominent **Start / Stop** button communicated via **color + icon + text**, Per-Monitor V2 High-DPI, Light/Dark themes, system font scaling, full keyboard navigation, and UI Automation labels.
8. **Replayable live spotlight tutorial:** Always-visible **Tutorial** button in the main window and tray menu; optional 1-click-skippable offer on first launch. Dims the background and highlights real controls one at a time with `Step X of Y`, `Back`, `Next`, `Skip`, full keyboard navigation (`Enter`/`Space`/`Esc`), at least one hands-on interactive step, and replay without modifying saved user settings.

## Rationale & Trade-offs

- Keeping the app on the Taskbar when minimized avoids the common Windows 11 pitfall where non-technical users lose newly installed apps inside the tray overflow chevron.
- Banning forced taskbar-pinning hacks keeps the app compliant with Windows 10/11 restrictions and protects antivirus reputation.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [001 — Tech Stack & Clean Architecture](001-tech-stack-and-clean-architecture.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [004 — Teams Presence Research Plan](004-teams-presence-research-plan.md)
- [AGENTS.md](../../AGENTS.md)
- [PLAN.md](../../PLAN.md)
