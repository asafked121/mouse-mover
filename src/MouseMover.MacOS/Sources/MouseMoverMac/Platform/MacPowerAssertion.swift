import Foundation
import IOKit.pwr_mgt
import MouseMoverMacCore

/// Holds and releases an IOKit display sleep-prevention assertion while active.
final class MacPowerAssertion: PowerAssertionProtocol {
    private var assertionID: IOPMAssertionID = 0
    private var isHeld = false

    deinit {
        release()
    }

    func acquireKeepAwake() -> Bool {
        if isHeld {
            return true
        }

        var id: IOPMAssertionID = 0
        let reason = "Mouse Mover is keeping your Mac awake" as CFString
        let result = IOPMAssertionCreateWithName(
            kIOPMAssertionTypePreventUserIdleDisplaySleep as CFString,
            IOPMAssertionLevel(kIOPMAssertionLevelOn),
            reason,
            &id
        )

        if result == kIOReturnSuccess {
            assertionID = id
            isHeld = true
            return true
        }

        return false
    }

    func release() {
        guard isHeld else { return }
        IOPMAssertionRelease(assertionID)
        assertionID = 0
        isHeld = false
    }
}
