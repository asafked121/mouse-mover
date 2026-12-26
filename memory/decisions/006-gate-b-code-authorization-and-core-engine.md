# Decision 006 — Gate B Code Authorization & Cross-Platform Core Engine

- **Status:** Active (Gate B Approved — Phase 3 Complete)
- **Date:** 2026-12-25
- **Phase:** Phase 2 → Phase 3 Complete

## Context

With [docs/RESEARCH.md](../../docs/RESEARCH.md) (Gate A) and [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md) (Phase 2) complete, the user authorized starting Phase 3 implementation (`MouseMover.Core` and `MouseMover.Core.Tests`), lifting the `SPECIFICATION ONLY` gate.

## Decision & Outcomes

1. **Solution & hygiene scaffolded:** Added `.gitignore`, `.editorconfig`, and `MouseMover.sln` with strict `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>` (`packages.lock.json` committed for both projects).
2. **`MouseMover.Core` (`net8.0`):** Zero third-party NuGet dependencies, zero Win32/UI/network dependencies. Implements:
   - All 8 Core abstraction interfaces (`IInputSimulator`, `IIdleTimeProvider`, `IPowerAssertion`, `ISettingsStore`, `IStartupManager`, `IClock`, `IRandomProvider`, `ISessionStateMonitor`).
   - Explicit 5-state `MouseMoverStateMachine` (`Idle`, `Active`, `YieldingToUser`, `Paused`, `Tutorial`) with strict `IPowerAssertion` ownership, hook-free self-input disambiguation (`AbsorptionGuard = 500 ms`, `YieldGracePeriod = 15 s`, baseline captured on entry and on each micro-motion leg), unsigned 32-bit wraparound math (`IdleTickMath`), Auto-Stop countdown in `Active`/`YieldingToUser`, session lock/unlock handling, non-destructive `Tutorial` snapshot/restore + preview nudge, and plain-English error boundaries.
   - `NudgeTimingPolicy` & `MotionPatternGenerator` (jittered presets strictly under Teams' 300 s threshold, balanced net-zero `±1 px` round-trip ≤ 100 ms, gentle `~5 px` tutorial preview).
   - `UserSettings`, `SettingsValidator` (strict non-polymorphic `System.Text.Json`), and `AtomicFileSettingsStore` (random sibling temp file + `Flush(true)` + atomic `File.Move`).
   - 5-step `TutorialController` matching [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md) §4.3.
3. **`MouseMover.Core.Tests` (`net8.0`, `<RollForward>Major</RollForward>`):** Pinned `Microsoft.NET.Test.Sdk` (`17.12.0`), `xunit` (`2.9.3`), and `xunit.runner.visualstudio` (`2.8.2`). All **30 / 30 deterministic tests pass** (0 warnings, 0 errors, 0 vulnerable packages).
4. **Baseline disambiguation nuance:** On entering `Active`, `_lastTrackedInputTick` is seeded to current `GetLastInputTick()` alongside a `500 ms` `AbsorptionGuard`, absorbing follow-through from clicking **Start** while still immediately detecting subsequent user mouse/keyboard input after 500 ms.

## Verification Results

- `dotnet build MouseMover.sln --no-restore -c Release` → **0 warnings, 0 errors**
- `dotnet test MouseMover.sln --no-build -c Release` → **30 passed, 0 failed** (0.44 s on macOS `.NET 9.0.2` via `RollForward=Major`)
- `dotnet list MouseMover.sln package --vulnerable --include-transitive` → **0 vulnerable packages**

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [AGENTS.md](../../AGENTS.md)
- [README.md](../../README.md)
- [docs/ARCHITECTURE_AND_UX.md](../../docs/ARCHITECTURE_AND_UX.md)
- [001 — Tech Stack & Clean Architecture](001-tech-stack-and-clean-architecture.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [005 — Gate A Parameters & Tray Approach](005-gate-a-parameters-and-tray-approach.md)