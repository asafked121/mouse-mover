# Decision 009 — Per-User Inno Setup Installer & Automated CI/CD Pipeline

- **Status:** Active (Phase 6 Complete)
- **Date:** 2026-12-25
- **Phase:** Phase 6 — Zero-Prerequisite Per-User Installer & Automated CI/CD

## Context

With all four solution projects building cleanly ([006](006-gate-b-code-authorization-and-core-engine.md), [007](007-windows-platform-layer-audit.md), [008](008-wpf-app-taskbar-tray-and-tutorial.md)), Phase 6 packages the app into a single zero-admin, zero-prerequisite installer (`MouseMover-Setup.exe`) and automates build, test, security audit, signing, checksums, and smoke testing on `windows-latest` GitHub Actions.

## Decision & Implementation

1. **Locked-mode self-contained `win-x64` support (`MouseMover.App.csproj`):**
   - Added `<RuntimeIdentifiers>win-x64</RuntimeIdentifiers>` and refreshed `packages.lock.json` so `dotnet restore --locked-mode` covers self-contained Windows publishing deterministically.
2. **Per-user Inno Setup installer (`installer/MouseMover.iss`):**
   - `PrivilegesRequired=lowest` (zero UAC/admin prompt) and `PrivilegesRequiredOverridesAllowed=` (disallows escalation override).
   - Installs to `{localappdata}\Programs\MouseMover` with `UninstallDisplayName=Mouse Mover` and `AppMutex=Local\MouseMover_SingleInstance`.
   - Always creates Start Menu shortcut; optional Desktop shortcut (unchecked by default); **never** force-pins to the taskbar.
   - `CurUninstallStepChanged(usPostUninstall)` always deletes any opt-in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\MouseMover` entry and, when interactive, offers in plain English to delete `{localappdata}\MouseMover`.
3. **GitHub Actions CI/CD (`.github/workflows/ci-release.yml`):**
   - Runs on `windows-latest` with least-privilege `permissions: contents: read` (only the separate `publish-release` job on `v*` tags requests `contents: write`).
   - Steps: locked restore → Release build (`TreatWarningsAsErrors=true`) → `dotnet test` → NuGet vulnerability gate → static security invariant check (only 3 `System32`-locked P/Invokes + `asInvoker` manifest) → self-contained `win-x64` ReadyToRun publish → optional Authenticode signing (`SIGNING_CERT_PFX_BASE64` + `SIGNING_CERT_PASSWORD`, RFC 3161 SHA-256 timestamp, `always()` temp-cert cleanup) → Inno Setup compile → `SHA256SUMS.txt` → silent per-user install/uninstall smoke test → artifact upload → tag-triggered GitHub Release.

## Verification

- `dotnet restore MouseMover.sln --locked-mode` → passed cleanly across all 4 projects (~107 ms each).
- `dotnet build MouseMover.sln --no-restore -c Release` → **0 warnings, 0 errors**.
- `dotnet test tests/MouseMover.Core.Tests/MouseMover.Core.Tests.csproj --no-build -c Release` → **30 passed, 0 failed**.
- `dotnet list MouseMover.sln package --vulnerable --include-transitive` → **0 vulnerable packages**.
- Automated validation of `.github/workflows/ci-release.yml` (indentation, required gates) and `installer/MouseMover.iss` (`PrivilegesRequired=lowest`, `{localappdata}\Programs\MouseMover`, `AppMutex`, `HKCU` uninstall cleanup, settings prompt, zero forced taskbar pinning) → **PASSED**.
- *Note:* First live execution of `ISCC.exe`, Authenticode signing, and silent install/uninstall smoke test occurs when pushed to GitHub (`windows-latest` runner).

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [AGENTS.md](../../AGENTS.md)
- [README.md](../../README.md)
- [installer/MouseMover.iss](../../installer/MouseMover.iss)
- [.github/workflows/ci-release.yml](../../.github/workflows/ci-release.yml)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [008 — WPF Desktop App, Taskbar/Tray & Spotlight Tutorial](008-wpf-app-taskbar-tray-and-tutorial.md)