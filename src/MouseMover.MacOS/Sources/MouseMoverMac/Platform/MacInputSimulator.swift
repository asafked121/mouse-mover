import AppKit
import ApplicationServices
import CoreGraphics
import MouseMoverMacCore

/// Thin macOS input adapter using CoreGraphics CGEvent (.mouseMoved only).
/// Zero event taps, zero global keyboard hooks.
final class MacInputSimulator: InputSimulatorProtocol {
    var hasAccessibilityPermission: Bool {
        AXIsProcessTrusted()
    }

    func requestAccessibilityPermissionAndOpenSettings() {
        let promptKey = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
        let options = [promptKey: true] as CFDictionary
        _ = AXIsProcessTrustedWithOptions(options)

        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
            NSWorkspace.shared.open(url)
        }
    }

    func moveRelative(dx: Int, dy: Int) -> Bool {
        guard let currentEvent = CGEvent(source: nil) else {
            return false
        }

        let current = currentEvent.location
        let target = CGPoint(x: current.x + CGFloat(dx), y: current.y + CGFloat(dy))

        guard let moveEvent = CGEvent(
            mouseEventSource: nil,
            mouseType: .mouseMoved,
            mouseCursorPosition: target,
            mouseButton: .left
        ) else {
            return false
        }

        moveEvent.setIntegerValueField(.mouseEventDeltaX, value: Int64(dx))
        moveEvent.setIntegerValueField(.mouseEventDeltaY, value: Int64(dy))
        moveEvent.post(tap: .cghidEventTap)
        return true
    }
}
