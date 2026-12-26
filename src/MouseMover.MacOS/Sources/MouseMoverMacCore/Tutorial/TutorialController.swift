import Foundation

public struct TutorialStepDefinition: Equatable, Sendable {
    public let stepNumber: Int
    public let totalSteps: Int
    public let targetId: String
    public let title: String
    public let description: String
    public let isInteractive: Bool

    public init(
        stepNumber: Int,
        totalSteps: Int,
        targetId: String,
        title: String,
        description: String,
        isInteractive: Bool
    ) {
        self.stepNumber = stepNumber
        self.totalSteps = totalSteps
        self.targetId = targetId
        self.title = title
        self.description = description
        self.isInteractive = isInteractive
    }
}

/// Manages the 5-step interactive spotlight tutorial storyboard with non-destructive
/// snapshots so replaying never resets or overwrites saved user settings.
public final class TutorialController {
    public static let totalSteps = 5

    public let steps: [TutorialStepDefinition] = [
        TutorialStepDefinition(
            stepNumber: 1,
            totalSteps: totalSteps,
            targetId: "PrimaryStartStopButton",
            title: "Start with one click",
            description:
                "Click Start (or press Try a gentle nudge) to keep your Mac awake and Microsoft Teams showing Available. Don't worry—your cursor barely moves and returns right where it started.",
            isInteractive: true
        ),
        TutorialStepDefinition(
            stepNumber: 2,
            totalSteps: totalSteps,
            targetId: "TimingAndAutoStopPanel",
            title: "Pick your pace",
            description:
                "Choose how often you'd like a gentle nudge—Every 3 minutes works great for most people. You can also set an Auto-stop timer so it turns itself off after 1, 2, or 4 hours.",
            isInteractive: false
        ),
        TutorialStepDefinition(
            stepNumber: 3,
            totalSteps: totalSteps,
            targetId: "StatusPill",
            title: "It steps aside when you work",
            description:
                "Whenever you move your mouse or type, Mouse Mover immediately pauses and shows Waiting while you work. It only starts nudging again after 15 seconds of stillness.",
            isInteractive: false
        ),
        TutorialStepDefinition(
            stepNumber: 4,
            totalSteps: totalSteps,
            targetId: "MenuBarAndWindowIllustration",
            title: "Menu bar & closing the window",
            description:
                "Closing the window hides Mouse Mover neatly into the menu bar near the clock so it keeps running. Minimizing keeps it in your Dock—choose Quit from the menu bar icon to close completely.",
            isInteractive: false
        ),
        TutorialStepDefinition(
            stepNumber: 5,
            totalSteps: totalSteps,
            targetId: "KeepInDockIllustration",
            title: "Keep it one click away",
            description:
                "Want Mouse Mover always easy to find? Right-click its icon in the Dock, choose Options, and pick Keep in Dock.",
            isInteractive: false
        ),
    ]

    public private(set) var isActive = false
    public private(set) var stepIndex = 0
    public private(set) var interactiveStepCompleted = false
    public private(set) var settingsSnapshot: UserSettings?
    public private(set) var priorStateSnapshot: AppLifecycleState?

    public init() {}

    public var currentStep: TutorialStepDefinition {
        steps[stepIndex]
    }

    public var canGoBack: Bool {
        isActive && stepIndex > 0
    }

    public var canGoNext: Bool {
        isActive && stepIndex < steps.count - 1
    }

    public var isLastStep: Bool {
        isActive && stepIndex == steps.count - 1
    }

    public func start(currentSettings: UserSettings, priorState: AppLifecycleState) {
        isActive = true
        stepIndex = 0
        interactiveStepCompleted = false
        settingsSnapshot = currentSettings
        priorStateSnapshot = priorState
    }

    public func replay(currentSettings: UserSettings, priorState: AppLifecycleState) {
        start(currentSettings: currentSettings, priorState: priorState)
    }

    @discardableResult
    public func next() -> Bool {
        guard isActive else { return false }

        if stepIndex < steps.count - 1 {
            stepIndex += 1
            return true
        }

        _ = complete()
        return false
    }

    @discardableResult
    public func back() -> Bool {
        guard isActive, stepIndex > 0 else { return false }
        stepIndex -= 1
        return true
    }

    public func markInteractiveStepCompleted() {
        if isActive && currentStep.isInteractive {
            interactiveStepCompleted = true
        }
    }

    @discardableResult
    public func skip() -> UserSettings? {
        exitAndReturnSnapshot()
    }

    @discardableResult
    public func complete() -> UserSettings? {
        exitAndReturnSnapshot()
    }

    private func exitAndReturnSnapshot() -> UserSettings? {
        let snapshot = settingsSnapshot
        isActive = false
        stepIndex = 0
        settingsSnapshot = nil
        priorStateSnapshot = nil
        return snapshot
    }
}
