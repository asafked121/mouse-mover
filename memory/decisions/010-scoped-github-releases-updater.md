# Decision 010 — Scoped GitHub Releases Updater (User-Authorized Amendment)

- **Status:** Active (Amends [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md) §1 & §3)
- **Date:** 2026-12-25
- **Phase:** Post-v1.0.1 Enhancement

## Context

The user explicitly requested:
1. Automatic update checks that politely ask if they want to update when a newer version exists.
2. A **Check for updates** button (in the main window and tray menu) that confirms whether they are up to date.

This intersected with [AGENTS.md](../../AGENTS.md) §7.1 (*"Offline-Only — no HttpClient or update pings"*). After clarifying the conflict directly with the user, the user approved a narrow, strictly scoped amendment to allow read-only HTTPS checks against **GitHub Releases only**, with mandatory SHA-256 verification before launching the downloaded installer.

## Decision

1. **Strictly scoped network allowlist (zero telemetry):**
   - Only read-only HTTPS `GET` requests to exact allowlisted hosts are permitted:
     - `api.github.com` (checking `/repos/asafked121/mouse-mover/releases/latest`)
     - `github.com`
     - `objects.githubusercontent.com`
     - `release-assets.githubusercontent.com`
   - `AllowAutoRedirect = false` with manual redirect validation (max 5 hops) rejecting HTTP downgrades or off-host redirects.
   - Zero analytics, telemetry, tracking IDs, device info, or remote crash uploads.
2. **Mandatory integrity verification & user consent:**
   - Startup check is silent when up to date or offline; shows a non-blocking **Update available** prompt only when a strictly newer semver release is found.
   - Manual **Check for updates** reports *"You're up to date (vX.Y.Z)."*, prompts on update, or shows a calm plain-English notice if offline/unreachable.
   - Downloading and installing occur **only** after clicking **Update now**.
   - Streams `SHA256SUMS.txt` (64 KB cap) and `MouseMover-Setup.exe` (150 MB cap) into `%LOCALAPPDATA%\MouseMover\updates\`, verifies SHA-256 in constant time (`CryptographicOperations.FixedTimeEquals`), deletes temp file on mismatch, and launches only the verified `.exe` inside `UpdatesDirectory` (`UseShellExecute = false`, never shells).
3. **Architecture preservation:**
   - Core (`MouseMover.Core`) stays 100% offline with pure parsing/validation (`UpdateReleaseParser`, `IUpdateService`, `UpdateModels`) tested deterministically in `MouseMover.Core.Tests`.
   - Network/crypto/process logic lives strictly inside `MouseMover.Platform.Windows/Updates/GitHubUpdateService.cs`.

## Related

- [Memory Index](../INDEX.md)
- [Timeline](../timeline.md)
- [AGENTS.md](../../AGENTS.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [009 — Per-User Inno Setup Installer & CI/CD Pipeline](009-per-user-installer-and-cicd-pipeline.md)