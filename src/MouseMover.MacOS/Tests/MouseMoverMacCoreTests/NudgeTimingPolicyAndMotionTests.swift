import XCTest
@testable import MouseMoverMacCore

final class NudgeTimingPolicyAndMotionTests: XCTestCase {
    func testJitterRangesStayWithinApprovedBounds() {
        for preset in IntervalPreset.allCases {
            let range = NudgeTimingPolicy.jitterRange(for: preset)
            let low = NudgeTimingPolicy.nextNudgeDelay(for: preset, random: FakeRandomProvider(values: [range.lowerBound]))
            let high = NudgeTimingPolicy.nextNudgeDelay(for: preset, random: FakeRandomProvider(values: [range.upperBound]))
            XCTAssertEqual(low, TimeInterval(range.lowerBound))
            XCTAssertEqual(high, TimeInterval(range.upperBound))
            XCTAssertLessThan(high, 300.0, "All presets must stay safely under Teams' 5-minute threshold")
        }
    }

    func testAutoStopDurations() {
        XCTAssertNil(NudgeTimingPolicy.autoStopDuration(for: .never))
        XCTAssertEqual(NudgeTimingPolicy.autoStopDuration(for: .oneHour), 3600)
        XCTAssertEqual(NudgeTimingPolicy.autoStopDuration(for: .twoHours), 7200)
        XCTAssertEqual(NudgeTimingPolicy.autoStopDuration(for: .fourHours), 14400)
    }

    func testNormalNudgeAlternatesAxesAndSumsToZero() {
        let generator = MotionPatternGenerator()
        let first = generator.createNormalNudge(random: FakeRandomProvider(values: [0, 50]))
        let second = generator.createNormalNudge(random: FakeRandomProvider(values: [1, 70]))

        XCTAssertEqual(first.count, 2)
        XCTAssertEqual(first[0].dx, 1)
        XCTAssertEqual(first[0].dy, 0)
        XCTAssertEqual(first.reduce(0) { $0 + $1.dx }, 0)
        XCTAssertEqual(first.reduce(0) { $0 + $1.dy }, 0)

        XCTAssertEqual(second.count, 2)
        XCTAssertEqual(second[0].dx, 0)
        XCTAssertEqual(second[0].dy, -1)
        XCTAssertEqual(second.reduce(0) { $0 + $1.dx }, 0)
        XCTAssertEqual(second.reduce(0) { $0 + $1.dy }, 0)
    }

    func testTutorialPreviewNudgeReturnsToOrigin() {
        let steps = MotionPatternGenerator.createTutorialPreviewNudge()
        XCTAssertEqual(steps.reduce(0) { $0 + $1.dx }, 0)
        XCTAssertEqual(steps.reduce(0) { $0 + $1.dy }, 0)
        XCTAssertEqual(steps.last?.delayAfter, 0)
    }
}
