# Decision 003 — Security & Privacy Invariants

- **Status:** Active
- **Date:** 2026-12-25
- **Phase:** Phase 0 (Specification & Planning)

## Context

Because the app simulates mouse movement, reads idle time, and ships as a downloadable installer sent directly to non-technical users, trust, least privilege, and an auditable minimal attack surface are non-negotiable.

## Decision

1. **Offline-only & zero telemetry:** No network access whatsoever (`HttpClient`, sockets, DNS, analytics, update pings, or remote crash uploads are forbidden). *(Amended narrowly for read-only GitHub Releases update checks with mandatory SHA-256 verification by [010 — Scoped GitHub Releases Updater](010-scoped-github-releases-updater.md); zero telemetry/analytics remains absolute.)*
2. **Least privilege:** Application manifest declares `requestedExecutionLevel level="asInvoker"`. Never prompt for UAC/admin; never write to `Program Files`, `Windows`, or `HKLM`. All persistent data lives under `%LOCALAPPDATA%\MouseMover\`.
3. **Minimal, auditable Win32 API surface:**
   - **Permitted:** `SendInput` (relative `MOUSEEVENTF_MOVE` only), `GetLastInputInfo` (idle timestamp only), `SetThreadExecutionState` (sleep prevention while active).
   - **Forbidden:** Global hooks (`SetWindowsHookEx`, `SetWinEventHook`), reading keyboard input/clipboard/mouse history, screenshots, window-title snooping, launching shells (`cmd.exe`, `powershell.exe`), DLL injection, cross-process memory access, and undocumented taskbar-pinning hacks.
4. **DLL hijacking prevention:** Every `[DllImport]` / `[LibraryImport]` MUST carry `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]`.
5. **Safe settings & file I/O:** Strictly typed `System.Text.Json` DTOs only (no `BinaryFormatter`, `NetDataContractSerializer`, `JavaScriptSerializer`, or polymorphic deserialization). Validate and clamp every loaded value. Save atomically via temp sibling file inside `%LOCALAPPDATA%\MouseMover\` (never predictable filenames in shared `%TEMP%`).
6. **Privacy-safe logging:** Log lifecycle events and errors only in size-capped rolling files under `%LOCALAPPDATA%\MouseMover\logs`—never keystrokes, cursor coordinates over time, window titles, filenames, or user content.
7. **Supply-chain & release integrity:** Minimize NuGet dependencies, pin exact versions, commit `packages.lock.json` (locked restore in CI), run `dotnet list package --vulnerable --include-transitive` in CI, sign binaries/installer with Authenticode on release tags, and publish `SHA256SUMS.txt`.

## Rationale & Trade-offs

- Staying strictly `asInvoker` with only three Win32 APIs maximizes antivirus trust, simplifies auditing, and enables zero-admin installation.
- **Trade-off:** Under Windows UIPI, unprivileged `SendInput` may not apply while an elevated (Administrator) window has focus. This boundary is explicitly documented and investigated in [004 — Teams Presence Research Plan](004-teams-presence-research-plan.md) rather than weakened.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [001 — Tech Stack & Clean Architecture](001-tech-stack-and-clean-architecture.md)
- [002 — Taskbar, System Tray & UX Design](002-taskbar-tray-and-ux.md)
- [004 — Teams Presence Research Plan](004-teams-presence-research-plan.md)
- [AGENTS.md](../../AGENTS.md)
