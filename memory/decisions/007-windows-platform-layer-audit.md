# Decision 007 — Windows Platform Layer & Win32 Surface Audit

- **Status:** Active (Phase 4 Complete)
- **Date:** 2026-12-25
- **Phase:** Phase 4 — Minimal Auditable Windows Platform Layer

## Context

With `MouseMover.Core` and `MouseMover.Core.Tests` passing deterministically ([006 — Gate B Code Authorization & Core Engine](006-gate-b-code-authorization-and-core-engine.md)), Phase 4 implements the thin Windows adapter layer bridging Core interfaces to Win32 APIs while strictly enforcing every security invariant in [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md) and [AGENTS.md](../../AGENTS.md) §7.

## Decision & Implementation

1. **`src/MouseMover.Platform.Windows/MouseMover.Platform.Windows.csproj`:**
   - Targets `net8.0-windows` with `<EnableWindowsTargeting>true</EnableWindowsTargeting>` (so compilation & analyzer checks run on macOS/Linux as well as Windows CI).
   - Uses `<FrameworkReference Include="Microsoft.WindowsDesktop.App" />` — **zero third-party NuGet dependencies**.
   - Enables `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`.
2. **Minimal Win32 surface (`Native/NativeMethods.cs`):**
   - Exclusively imports **3 functions**: `SendInput` (`user32.dll`), `GetLastInputInfo` (`user32.dll`), and `SetThreadExecutionState` (`kernel32.dll`).
   - All 3 carry `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` and `ExactSpelling = true`.
   - `InputUnion` includes `MouseInput`, `KeybdInput`, and `HardwareInput` purely so `Marshal.SizeOf<Input>()` matches Win32 `sizeof(INPUT)` (40 bytes x64 / 28 bytes x86); only `InputMouse` + `MouseEventMove` is ever populated or sent.
3. **Zero-business-logic adapters:**
   - `WindowsInputSimulator` (`IInputSimulator`) — strictly relative `MOUSEEVENTF_MOVE`.
   - `WindowsIdleTimeProvider` (`IIdleTimeProvider`) — `GetLastInputInfo` + `unchecked((uint)Environment.TickCount)`.
   - `WindowsPowerAssertion` (`IPowerAssertion`) — `ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED` and idempotent release to `ES_CONTINUOUS`.
   - `WindowsStartupManager` (`IStartupManager`) — strictly per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`"MouseMover"`), plain-English failure message, never elevates.
   - `WindowsSessionStateMonitor` (`ISessionStateMonitor`) — `SystemEvents.SessionSwitch` lock/unlock monitor with clean `Dispose()`.
   - `SystemClock` (`IClock`) & `SystemRandomProvider` (`IRandomProvider`).
   - `WindowsAppDataPaths` (`%LOCALAPPDATA%\MouseMover\`) & `RollingFileLogger` (thread-safe, 512 KB × 2 files = 1 MB max, sanitized events only, never throws).

## Verification & Audit Results

- `dotnet build MouseMover.sln --no-restore -c Release` → **0 warnings, 0 errors** across all 3 projects (`Core`, `Platform.Windows`, `Core.Tests`).
- `dotnet test tests/MouseMover.Core.Tests/MouseMover.Core.Tests.csproj --no-build -c Release` → **30 passed, 0 failed**.
- `dotnet list MouseMover.sln package --vulnerable --include-transitive` → **0 vulnerable packages** across all 3 projects.
- Automated source audit across all 10 C# files confirmed **only** `SendInput`, `GetLastInputInfo`, and `SetThreadExecutionState` as P/Invoke imports, all with `DllImportSearchPath.System32`, and zero forbidden API calls (the single grep match for `HKLM` was the doc comment *"never HKLM"* in `WindowsStartupManager.cs`).
- *Hardware caveat:* Live execution of Win32 P/Invoke behavior (`SendInput`, `GetLastInputInfo`, `SetThreadExecutionState`, `HKCU` startup, `SessionSwitch`) must still be verified on Windows CI / a Windows 10/11 machine in Phase 6–7.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [AGENTS.md](../../AGENTS.md)
- [README.md](../../README.md)
- [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [006 — Gate B Code Authorization & Core Engine](006-gate-b-code-authorization-and-core-engine.md)
- [Windows UIPI & Taskbar/Tray Realities](../concepts/windows-uipi-and-taskbar-tray-realities.md)