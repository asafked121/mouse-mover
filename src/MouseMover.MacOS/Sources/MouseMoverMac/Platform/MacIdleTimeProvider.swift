import CoreGraphics
import Foundation
import MouseMoverMacCore

/// Reads elapsed idle time directly from CoreGraphics without installing hooks or event taps.
final class MacIdleTimeProvider: IdleTimeProviderProtocol {
    func secondsSinceLastInput() -> TimeInterval {
        // Use the most recent of mouse/keyboard/scroll events via the documented combined session state.
        let eventType = CGEventType(rawValue: ~0)! // kCGAnyInputEventType
        let seconds = CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: eventType)
        guard seconds.isFinite, seconds >= 0 else {
            return 0
        }
        return seconds
    }
}
