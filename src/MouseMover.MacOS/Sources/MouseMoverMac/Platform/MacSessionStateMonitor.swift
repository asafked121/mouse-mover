import Foundation
import MouseMoverMacCore

/// Observes macOS screen lock and unlock notifications via DistributedNotificationCenter.
final class MacSessionStateMonitor: SessionStateMonitorProtocol {
    private let center = DistributedNotificationCenter.default()
    private var lockObserver: NSObjectProtocol?
    private var unlockObserver: NSObjectProtocol?

    private(set) var isSessionLocked: Bool = false
    var onSessionLocked: (() -> Void)?
    var onSessionUnlocked: (() -> Void)?

    init() {
        lockObserver = center.addObserver(
            forName: NSNotification.Name("com.apple.screenIsLocked"),
            object: nil,
            queue: .main
        ) { [weak self] _ in
            guard let self else { return }
            self.isSessionLocked = true
            self.onSessionLocked?()
        }

        unlockObserver = center.addObserver(
            forName: NSNotification.Name("com.apple.screenIsUnlocked"),
            object: nil,
            queue: .main
        ) { [weak self] _ in
            guard let self else { return }
            self.isSessionLocked = false
            self.onSessionUnlocked?()
        }
    }

    deinit {
        if let lockObserver {
            center.removeObserver(lockObserver)
        }
        if let unlockObserver {
            center.removeObserver(unlockObserver)
        }
    }
}
