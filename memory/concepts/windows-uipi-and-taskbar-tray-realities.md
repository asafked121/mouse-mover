# Concept — Windows UIPI & Taskbar/Tray Realities

- **Last Updated:** 2026-12-25
- **Source Report:** [docs/RESEARCH.md](../../docs/RESEARCH.md)

## Summary

Operating strictly as a standard-user (`asInvoker`), zero-hack desktop utility on Windows 10/11 comes with well-defined OS boundaries around input injection, taskbar buttons, and Windows 11's hidden tray overflow. Understanding these constraints up front lets us design honest, dependable UX without weakening security invariants.

## Key OS Realities

### 1. Injected Input & UIPI (`asInvoker`)
- **`LLMHF_INJECTED`:** Standard user-mode `SendInput` automatically flags events as injected to low-level mouse hooks (`WH_MOUSE_LL`). We never attempt to bypass or mask this flag (no kernel drivers or evasion hacks).
- **UIPI boundary:** A medium-integrity (`asInvoker`) process cannot inject `SendInput` into a higher-integrity (Administrator) foreground window. `SetThreadExecutionState` continues preventing sleep during that time, and cursor nudges resume normally once focus returns to a standard window.

### 2. Windows 11 System Tray Overflow (`^`)
- Windows 11 hides newly installed tray icons behind the **overflow chevron (`^`)** by default until the user manually enables them in Settings.
- Post-22H2 restrictions break legacy `TB_BUTTONCOUNT` enumeration, and forced registry/COM/XML pinning is forbidden by [AGENTS.md §4 & §7.3](../../AGENTS.md).
- **UX mitigation:** Keep the app on the main Taskbar when minimized; show a friendly one-time tip on Close (`X`) to tray explaining the `^` arrow and `Quit`; include a 1-step visual **Pin to taskbar** tip in Tutorial Step 5.

### 3. WPF Taskbar & Tray Implementation
- **Taskbar hover controls:** Native WPF `TaskbarItemInfo` / `ThumbButtonInfo` has a hard Windows shell limit of **7 buttons** (we only need `Start`/`Pause`).
- **System Tray icon:** WPF has no built-in `NotifyIcon`. Prefer built-in **`System.Windows.Forms.NotifyIcon`** (`<UseWindowsForms>true</UseWindowsForms>` in `MouseMover.App` only) to keep **zero third-party NuGet dependencies** rather than adding `H.NotifyIcon.Wpf`.

## Related

- [docs/RESEARCH.md](../../docs/RESEARCH.md)
- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [Decision 002 — Taskbar, System Tray & UX Design](../decisions/002-taskbar-tray-and-ux.md)
- [Decision 003 — Security & Privacy Invariants](../decisions/003-security-and-privacy-invariants.md)
- [Decision 004 — Teams Presence Research Plan](../decisions/004-teams-presence-research-plan.md)
- [Teams Idle & Sleep Mechanics](teams-idle-and-sleep-mechanics.md)
- [Natural Motion & Self-Input Disambiguation](natural-motion-and-self-input-disambiguation.md)
