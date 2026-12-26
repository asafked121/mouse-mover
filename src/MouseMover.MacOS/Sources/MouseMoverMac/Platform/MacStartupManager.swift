import Foundation
import MouseMoverMacCore
import ServiceManagement

/// Manages the opt-in per-user macOS Login Item via SMAppService.mainApp (macOS 13+).
final class MacStartupManager: StartupManagerProtocol {
    func isEnabled() -> Bool {
        SMAppService.mainApp.status == .enabled
    }

    func setEnabled(_ enabled: Bool) -> StartupChangeResult {
        do {
            if enabled {
                try SMAppService.mainApp.register()
            } else {
                try SMAppService.mainApp.unregister()
            }
            return StartupChangeResult(succeeded: true, isEnabled: isEnabled())
        } catch {
            let message = enabled
                ? "Couldn't turn on Start when I log in. Move Mouse Mover into Applications and try again."
                : "Couldn't turn off Start when I log in right now. You can remove it in System Settings → General → Login Items."
            return StartupChangeResult(succeeded: false, isEnabled: isEnabled(), errorMessage: message)
        }
    }
}
