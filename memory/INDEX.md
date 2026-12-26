# Agent Memory — Index (Map of Content)

This is the central hub of the repository's ever-expanding, interconnected agent memory graph. Every agent **MUST** read this index before acting and update it (plus linked notes and [timeline.md](timeline.md)) after completing meaningful work.

---

## Live Project Snapshot

- **Current Phase:** Windows Phase 6 Complete + Native macOS Edition Implemented
- **Code Gate:** **OPEN** (Windows: 4 projects building with 0 warnings, 51/51 tests; macOS: Swift/SwiftUI app building cleanly in release mode, 24/24 tests; 3-workflow CI/Release on unified `v*` stream)
- **Next Milestone:** **Phase 7** — Real-world Windows 10/11, macOS 13+ & Microsoft Teams validation checklist and release sign-off
- **Primary Spec:** [AGENTS.md](../AGENTS.md)
- **Master Roadmap:** [PLAN.md](../PLAN.md)
- **Research Report:** [docs/RESEARCH.md](../docs/RESEARCH.md)
- **Architecture & UX Spec:** [docs/ARCHITECTURE_AND_UX.md](../docs/ARCHITECTURE_AND_UX.md)
- **Public Front Door:** [README.md](../README.md)

---

## How to Use & Expand This Memory

- **Before acting:** Start here, follow links relevant to your task, and verify current constraints in [AGENTS.md](../AGENTS.md).
- **After acting:** Add/update notes in `decisions/` or `concepts/` with a `## Related` section containing **bidirectional relative Markdown links**, update this index, and append a dated entry to [timeline.md](timeline.md).
- **Preserve history:** Never delete or silently rewrite past decisions—create a new decision record and mark the old one `Superseded by [...]`. Never store secrets or personal data.

---

## Chronological Log

- [timeline.md](timeline.md) — Append-only history of milestones, decisions, phase transitions, and agent handoffs.

---

## Decision Records (`decisions/`)

- [001 — Tech Stack & Clean Architecture](decisions/001-tech-stack-and-clean-architecture.md) — `.NET 8`, WPF, Inno Setup, 4-project Clean Architecture, explicit FSM, cross-platform core/tests (`Active`)
- [002 — Taskbar, System Tray & UX Design](decisions/002-taskbar-tray-and-ux.md) — Minimize to Taskbar, Close (`X`) to Tray with one-time tip, no forced pinning hacks, plain English, replayable spotlight tutorial (`Active`)
- [003 — Security & Privacy Invariants](decisions/003-security-and-privacy-invariants.md) — Offline-only, `asInvoker`, minimal Win32 API surface, `System32` DLL search paths, validated atomic JSON, pinned deps, Authenticode + SHA-256 (`Active`)
- [004 — Teams Presence Research Plan](decisions/004-teams-presence-research-plan.md) — Phase 1 research scope before locking movement/jitter/disambiguation parameters (`Completed — Gate A Approved`)
- [005 — Gate A Parameters & Tray Approach](decisions/005-gate-a-parameters-and-tray-approach.md) — Locked dual mechanism, `Every 1 / 3 / 4 min` jitter, `±1 px` round-trip, hook-free `AbsorptionGuard`, zero-admin UIPI handling, and built-in `NotifyIcon` (`Active`)
- [006 — Gate B Code Authorization & Core Engine](decisions/006-gate-b-code-authorization-and-core-engine.md) — Lifted `SPECIFICATION ONLY` gate; implemented `MouseMover.Core` & `MouseMover.Core.Tests` (30/30 passing, 0 warnings, 0 vulnerabilities) (`Active`)
- [007 — Windows Platform Layer & Win32 Surface Audit](decisions/007-windows-platform-layer-audit.md) — Implemented `MouseMover.Platform.Windows` (`net8.0-windows`, zero 3P NuGet deps); audited strictly 3 `System32`-locked Win32 imports (`Active`)
- [008 — WPF Desktop App, Taskbar/Tray & Spotlight Tutorial](decisions/008-wpf-app-taskbar-tray-and-tutorial.md) — Implemented `MouseMover.App` (`asInvoker`, `PerMonitorV2`, managed PNG-in-ICO, built-in `NotifyIcon`, 5-step spotlight tutorial, zero 3P NuGet deps) (`Active`)
- [009 — Per-User Inno Setup Installer & CI/CD Pipeline](decisions/009-per-user-installer-and-cicd-pipeline.md) — Added `installer/MouseMover.iss`, `.github/workflows/ci-release.yml`, and locked-mode `win-x64` self-contained restore (`Active`)
- [010 — Scoped GitHub Releases Updater](decisions/010-scoped-github-releases-updater.md) — User-authorized amendment allowing read-only HTTPS update checks & SHA-256-verified installer download from GitHub Releases only; zero telemetry (`Active`)
- [011 — Native Swift / SwiftUI macOS Edition](decisions/011-macos-native-swiftui-app.md) — Zero-dependency native macOS 13+ app mirroring the 5-state FSM, tutorial, settings validation, scoped updater, DMG packager, and unified CI/CD release pipeline (`Active`)

---

## Concepts & Research Notes (`concepts/`)

- **Primary Report:** [docs/RESEARCH.md](../docs/RESEARCH.md) — Full Phase 1 research report with citations, trade-off tables, and Gate A sign-off checklist.
- [Teams Idle & Sleep Mechanics](concepts/teams-idle-and-sleep-mechanics.md) — Teams' 5-minute (300 s) Away timeout, WebView2/web `IdleDetector`, background throttling, and separation of `SetThreadExecutionState` vs. `SendInput`.
- [Natural Motion & Self-Input Disambiguation](concepts/natural-motion-and-self-input-disambiguation.md) — Jittered presets (`Every 1 / 3 / 4 min`), balanced `±1 px` round-trip, tutorial preview nudge, hook-free `AbsorptionGuard` algorithm, and 32-bit tick wraparound safety.
- [Windows UIPI & Taskbar/Tray Realities](concepts/windows-uipi-and-taskbar-tray-realities.md) — `LLMHF_INJECTED`, UIPI under `asInvoker`, Windows 11 tray overflow (`^`), `ThumbButtonInfo` 7-button limit, and zero-3P-dep `System.Windows.Forms.NotifyIcon`.

---

## Next Phase Readiness (Phase 7 — Real-World Validation & Sign-Off)

1. Push to GitHub to run `.github/workflows/ci-release.yml` on `windows-latest` and download `MouseMover-Setup.exe` + `SHA256SUMS.txt` (optionally configure `SIGNING_CERT_PFX_BASE64` and `SIGNING_CERT_PASSWORD` secrets for Authenticode signing on `v*` tags).
2. Run the extended Windows 10/11 + Microsoft Teams presence matrix (New Teams desktop & web, multi-hour sessions, minimized/background windows, sleep timers, multi-monitor DPI scaling, and elevated-window UIPI behavior).
3. Complete the non-technical first-time user walkthrough (no-admin install, interactive spotlight tutorial, **Pin to taskbar** tip, minimize vs. close-to-tray tip, tutorial replay without losing settings, quit & clean uninstall) and finalize v1.0 security/privacy sign-off.
