# Decision 001 — Tech Stack & Clean Architecture

- **Status:** Active
- **Date:** 2026-12-25
- **Phase:** Phase 0 (Specification & Planning)

## Context

The app targets Windows 10/11 end users with zero prerequisites and zero admin prompts, while the maintainer may develop on macOS. It also needs sound computer science principles, strict separation of concerns, deterministic testing, and a minimal auditable native surface.

## Decision

1. **Runtime & UI:** Use `.NET 8 (LTS)` and `C#` with **WPF** for the Windows desktop UI (`net8.0-windows`) and pure `net8.0` for core logic and unit tests.
2. **Installer:** Package as a single self-contained per-user executable (`MouseMover-Setup.exe`) using **Inno Setup** (`PrivilegesRequired=lowest`, installing to `%LOCALAPPDATA%\Programs\MouseMover`).
3. **Clean Architecture (4 projects):**
   - `src/MouseMover.Core/` (`net8.0`) — pure domain logic, explicit finite state machine (`Idle`, `Active`, `YieldingToUser`, `Paused`, `Tutorial`), scheduler, validated settings, tutorial state machine, and platform interfaces (`IInputSimulator`, `IIdleTimeProvider`, `IPowerAssertion`, `ISettingsStore`, `IStartupManager`, `IClock`).
   - `src/MouseMover.Platform.Windows/` (`net8.0-windows`) — thin, auditable Win32 P/Invoke adapters and `HKCU` startup manager.
   - `src/MouseMover.App/` (`net8.0-windows`) — WPF MVVM presentation layer, taskbar/tray integration, and spotlight tutorial overlay.
   - `tests/MouseMover.Core.Tests/` (`net8.0`) — deterministic xUnit tests using fake `IClock` and mocked interfaces.
4. **Cross-platform workflow:** `MouseMover.Core` and `MouseMover.Core.Tests` must always build and pass `dotnet test` on macOS, Linux, and Windows. Windows projects and the installer build/verify on GitHub Actions (`windows-latest`).
5. **Engineering standards:** `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in CI, shared `.editorconfig`, plain-English error boundaries, and privacy-safe size-capped rolling logs in `%LOCALAPPDATA%\MouseMover\logs`.

## Rationale & Trade-offs

- **WPF over Electron/WinUI:** Native Windows look, crisp High-DPI support, strong UI Automation accessibility, mature taskbar/tray integration, and smaller footprint with no bundled browser runtime.
- **Explicit FSM over boolean flags:** Eliminates impossible state combinations and makes scheduling, yielding, auto-stop, and tutorial transitions straightforward to verify deterministically.
- **Trade-off:** WPF UI and Win32 adapters cannot be built or run natively on macOS, requiring Windows CI (`windows-latest`) or a Windows VM for Phases 4–7.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [002 — Taskbar, System Tray & UX Design](002-taskbar-tray-and-ux.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [AGENTS.md](../../AGENTS.md)
- [PLAN.md](../../PLAN.md)
