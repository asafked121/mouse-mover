# Decision 011 — Native Swift / SwiftUI macOS Edition

- **Status:** Active
- **Date:** 2026-12-25
- **Scope:** macOS desktop companion (`src/MouseMover.MacOS/`), DMG packaging (`installer/build-macos-dmg.sh`), and 3-workflow CI/Release pipeline (`ci-windows.yml`, `ci-macos.yml`, `release.yml`)

## Context

The user requested a macOS version of Mouse Mover reusing existing design, logic, and release conventions while keeping the workspace very clean. Two options were offered:
1. Native **Swift / SwiftUI** (tiny `.app`/`.dmg`, zero third-party deps, native Menu Bar & macOS APIs, mirroring Core FSM/tests/UX in Swift).
2. C# / .NET + Avalonia UI (reusing `MouseMover.Core.dll` directly, adding Avalonia NuGet deps, producing a ~70 MB self-contained bundle).

The user selected **Native Swift / SwiftUI**.

## Decision

1. **Swift Package Layout (`src/MouseMover.MacOS/`):**
   - `MouseMoverMacCore` (pure Swift library, zero AppKit/CoreGraphics/IOKit/network imports) mirroring the Windows Core:
     - 5-state explicit FSM (`idle`, `active`, `yieldingToUser`, `paused`, `tutorial`) with `NSLock` safety and hook-free `absorptionGuard` (500 ms).
     - Identical jittered presets (`Every 1 / 3 / 4 min`), balanced alternating `±1 px` round-trip micro-motion, and `~5 px` tutorial preview nudge.
     - Strict `Codable` `UserSettings` validation, clamping, and atomic sibling-file persistence.
     - 5-step macOS-tailored interactive spotlight tutorial (`MenuBarAndWindowIllustration` & `KeepInDockIllustration`).
     - Scoped `UpdateReleaseParser` enforcing HTTPS and the 4 GitHub Releases hosts against `/releases/latest` (and optional release arrays), matching `MouseMover-macOS.dmg` + `SHA256SUMS.txt` on unified `v*` tags.
   - `MouseMoverMac` (executable targeting macOS 13+):
     - Thin platform adapters using only documented macOS frameworks: `CoreGraphics` (`CGEvent` `.mouseMoved`, `CGEventSource.secondsSinceLastEventType`), `IOKit` (`IOPMAssertionCreateWithName` display sleep prevention), `DistributedNotificationCenter` (`com.apple.screenIsLocked` / `Unlocked`), `ServiceManagement` (`SMAppService.mainApp` opt-in Login Item), `CryptoKit` (SHA-256 verification), and `ApplicationServices` (`AXIsProcessTrusted` / `AXIsProcessTrustedWithOptions` for one-time Accessibility guidance).
     - SwiftUI main window (light/dark adaptive, VoiceOver accessibility labels, Accessibility permission banner, first-launch banner, update banner, and 5-step interactive spotlight overlay) paired with an `NSStatusBar` Menu Bar icon (`AppDelegate`).
     - Privacy-safe rolling log file under `~/Library/Logs/MouseMover/` (512 KB cap); settings and verified updates under `~/Library/Application Support/MouseMover/`.
   - `MouseMoverMacCoreTests` (25 deterministic XCTest unit tests with fakes, passing 25/25 with 0 warnings).
2. **Packaging (`installer/build-macos-dmg.sh`):**
   - Zero external binary assets: generates `AppIcon.icns` programmatically via headless-safe `CoreGraphics` + `ImageIO` + `iconutil`.
   - Strips extended attributes (`xattr -cr`) before `codesign`, supports ad-hoc signing locally and Developer ID identity via `MACOS_CODESIGN_IDENTITY`, produces `MouseMover-macOS.dmg` with an `/Applications` symlink and `SHA256SUMS.txt`.
   - Supports `--universal` (`arm64` + `x86_64`) on `macos-latest` CI.
3. **Industry-Standard 3-Workflow CI/Release Pattern:**
   - **`.github/workflows/ci-windows.yml`:** `push`/`pull_request` on `main` filtered by Windows `paths:`, with `concurrency: cancel-in-progress: true`.
   - **`.github/workflows/ci-macos.yml`:** `push`/`pull_request` on `main` filtered by macOS `paths:`, with `concurrency: cancel-in-progress: true`.
   - **`.github/workflows/release.yml`:** Triggered exclusively by `v*` tags — builds Windows & macOS in parallel, runs static security checks & smoke tests, merges `SHA256SUMS-windows.txt` + `SHA256SUMS-macos.txt` into `SHA256SUMS.txt`, and publishes **one** unified `Latest` GitHub Release with `MouseMover-Setup.exe`, `MouseMover-macOS.dmg`, and `SHA256SUMS.txt`.

## Security & Privacy Parity

- **Zero telemetry:** Same scoped GitHub Releases-only HTTPS `GET` policy with manual redirect validation (`URLSessionTaskDelegate`) and constant-time SHA-256 verification before mounting a verified `.dmg` via `/usr/bin/hdiutil` (no shell), atomically replacing the app bundle, and relaunching with `--wait-for-pid` (falling back to opening the `.dmg` in Finder if not writable).
- **Least privilege:** No sudo, no admin prompt, no global keyboard hooks, no event taps, no clipboard/screen capture, and no forced Dock pinning (1-step **Keep in Dock** tip inside the tutorial).
- **Zero third-party dependencies:** 100% Apple system frameworks and Swift standard library.

## Consequences

- Tiny ~1.1 MB native release binary (no .NET runtime bundle required on macOS).
- First-time macOS users grant Accessibility permission once via System Settings so `CGEvent` can post `.mouseMoved` micro-nudges; the app surfaces a clear, friendly banner with one-click **Open Settings** and **Check again** buttons.
- Windows and macOS cores stay cleanly separated in `src/MouseMover.Core/` and `src/MouseMover.MacOS/` without polluting the root directory or cross-contaminating build tooling.

## Related

- [001 — Tech Stack & Clean Architecture](001-tech-stack-and-clean-architecture.md)
- [003 — Security & Privacy Invariants](003-security-and-privacy-invariants.md)
- [009 — Per-User Inno Setup Installer & CI/CD Pipeline](009-per-user-installer-and-cicd-pipeline.md)
- [010 — Scoped GitHub Releases Updater](010-scoped-github-releases-updater.md)
- [INDEX.md](../INDEX.md)
- [timeline.md](../timeline.md)
- [README.md](../../README.md)
- [installer/build-macos-dmg.sh](../../installer/build-macos-dmg.sh)
- [.github/workflows/ci-release.yml](../../.github/workflows/ci-release.yml)
