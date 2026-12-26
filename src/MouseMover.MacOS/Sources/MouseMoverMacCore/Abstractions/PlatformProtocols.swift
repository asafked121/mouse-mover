import Foundation

/// Token returned by ClockProtocol to cancel a scheduled callback.
public protocol CancellableToken: AnyObject {
    func cancel()
}

/// Provides current time and timer scheduling for deterministic testing.
public protocol ClockProtocol: AnyObject {
    var now: Date { get }
    @discardableResult
    func schedule(after delay: TimeInterval, _ action: @escaping () -> Void) -> CancellableToken
}

/// Provides bounded integer randomness for deterministic jitter and motion tests.
public protocol RandomProviderProtocol: AnyObject {
    func nextInt(in range: ClosedRange<Int>) -> Int
}

/// Issues tiny relative cursor moves (macOS: CoreGraphics CGEvent .mouseMoved only).
public protocol InputSimulatorProtocol: AnyObject {
    var hasAccessibilityPermission: Bool { get }
    func moveRelative(dx: Int, dy: Int) -> Bool
}

/// Reads elapsed time since the user's last input event without installing hooks.
public protocol IdleTimeProviderProtocol: AnyObject {
    func secondsSinceLastInput() -> TimeInterval
}

/// Acquires and releases display sleep prevention (macOS: IOKit IOPMAssertion).
public protocol PowerAssertionProtocol: AnyObject {
    func acquireKeepAwake() -> Bool
    func release()
}

/// Reports screen lock and unlock events.
public protocol SessionStateMonitorProtocol: AnyObject {
    var isSessionLocked: Bool { get }
    var onSessionLocked: (() -> Void)? { get set }
    var onSessionUnlocked: (() -> Void)? { get set }
}

/// Loads and atomically saves validated user preferences.
public protocol SettingsStoreProtocol: AnyObject {
    func load() -> SettingsLoadResult
    func save(_ settings: UserSettings) -> SettingsSaveResult
}

/// Reads and toggles the opt-in per-user Login Item (default off).
public protocol StartupManagerProtocol: AnyObject {
    func isEnabled() -> Bool
    func setEnabled(_ enabled: Bool) -> StartupChangeResult
}

/// Scoped GitHub Releases updater contract.
public protocol UpdateServiceProtocol: AnyObject {
    func checkForUpdates(currentVersion: SemanticVersion) async -> UpdateCheckResult
    func downloadAndVerifyInstaller(release: UpdateReleaseInfo) async -> UpdateDownloadResult
    func installVerifiedUpdate(at path: String) async -> UpdateInstallResult
}
