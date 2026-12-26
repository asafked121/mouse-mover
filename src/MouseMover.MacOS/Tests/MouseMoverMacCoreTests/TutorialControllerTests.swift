import XCTest
@testable import MouseMoverMacCore

final class TutorialControllerTests: XCTestCase {
    func testFiveStepNavigationAndCompletion() {
        let controller = TutorialController()
        let saved = UserSettings(intervalPreset: .every4Minutes, autoStopPreset: .oneHour)

        XCTAssertEqual(controller.steps.count, 5)
        XCTAssertFalse(controller.isActive)

        controller.start(currentSettings: saved, priorState: .active)
        XCTAssertTrue(controller.isActive)
        XCTAssertEqual(controller.currentStep.stepNumber, 1)
        XCTAssertTrue(controller.currentStep.isInteractive)
        XCTAssertFalse(controller.canGoBack)
        XCTAssertTrue(controller.canGoNext)

        controller.markInteractiveStepCompleted()
        XCTAssertTrue(controller.interactiveStepCompleted)

        XCTAssertTrue(controller.next())
        XCTAssertEqual(controller.currentStep.stepNumber, 2)
        XCTAssertTrue(controller.canGoBack)

        XCTAssertTrue(controller.back())
        XCTAssertEqual(controller.currentStep.stepNumber, 1)

        // Advance through remaining steps.
        XCTAssertTrue(controller.next()) // 2
        XCTAssertTrue(controller.next()) // 3
        XCTAssertTrue(controller.next()) // 4
        XCTAssertTrue(controller.next()) // 5
        XCTAssertTrue(controller.isLastStep)
        XCTAssertFalse(controller.canGoNext)

        // Next on last step completes tutorial and leaves controller inactive.
        XCTAssertFalse(controller.next())
        XCTAssertFalse(controller.isActive)
    }

    func testReplayAndSkipPreserveSnapshot() {
        let controller = TutorialController()
        let saved = UserSettings(intervalPreset: .every1Minute, hasSeenFirstLaunchTutorial: true)

        controller.replay(currentSettings: saved, priorState: .paused)
        XCTAssertEqual(controller.settingsSnapshot, saved)
        XCTAssertEqual(controller.priorStateSnapshot, .paused)

        let restored = controller.skip()
        XCTAssertEqual(restored, saved)
        XCTAssertFalse(controller.isActive)
        XCTAssertNil(controller.settingsSnapshot)
    }
}
