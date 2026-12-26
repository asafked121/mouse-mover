import Foundation

public struct MotionStep: Equatable, Sendable {
    public let dx: Int
    public let dy: Int
    public let delayAfter: TimeInterval

    public init(dx: Int, dy: Int, delayAfter: TimeInterval) {
        self.dx = dx
        self.dy = dy
        self.delayAfter = delayAfter
    }
}

/// Generates balanced, net-zero relative micro-movement sequences so the cursor always
/// returns to its exact resting pixel with zero drift.
public final class MotionPatternGenerator {
    private var nextAxisHorizontal = true

    public init() {}

    public func createNormalNudge(random: RandomProviderProtocol) -> [MotionStep] {
        let sign = random.nextInt(in: 0...1) == 0 ? 1 : -1
        let rawDelayMs = random.nextInt(
            in: NudgeTimingPolicy.normalLegMinDelayMs...NudgeTimingPolicy.normalLegMaxDelayMs
        )
        let delayMs = min(
            max(rawDelayMs, NudgeTimingPolicy.normalLegMinDelayMs),
            NudgeTimingPolicy.normalLegMaxDelayMs
        )

        let horizontal = nextAxisHorizontal
        nextAxisHorizontal.toggle()

        let dx = horizontal ? sign : 0
        let dy = horizontal ? 0 : sign

        return [
            MotionStep(dx: dx, dy: dy, delayAfter: TimeInterval(delayMs) / 1000.0),
            MotionStep(dx: -dx, dy: -dy, delayAfter: 0),
        ]
    }

    /// Gentle visible ~5 px round-trip used strictly during the interactive Tutorial hands-on step.
    public static func createTutorialPreviewNudge() -> [MotionStep] {
        [
            MotionStep(dx: 2, dy: 0, delayAfter: 0.06),
            MotionStep(dx: 3, dy: 0, delayAfter: 0.07),
            MotionStep(dx: -3, dy: 0, delayAfter: 0.06),
            MotionStep(dx: -2, dy: 0, delayAfter: 0),
        ]
    }
}
