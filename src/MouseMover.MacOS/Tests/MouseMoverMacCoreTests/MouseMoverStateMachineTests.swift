import XCTest
@testable import MouseMoverMacCore

final class MouseMoverStateMachineTests: XCTestCase {
    private func makeSUT(
        settings: UserSettings = .default,
        randomValues: [Int] = [150, 0, 60]
    ) -> (
        MouseMoverStateMachine,
        FakeClock,
        FakeIdleTimeProvider,
        FakeInputSimulator,
        FakePowerAssertion,
        FakeSessionMonitor
    ) {
        let clock = FakeClock()
        let idle = FakeIdleTimeProvider(clock: clock)
        let input = FakeInputSimulator()
        let power = FakePowerAssertion()
        let random = FakeRandomProvider(values: randomValues, fallback: 150)
        let session = FakeSessionMonitor()
        let sm = MouseMoverStateMachine(
            inputSimulator: input,
            idleTime: idle,
            powerAssertion: power,
            clock: clock,
            random: random,
            sessionMonitor: session,
            initialSettings: settings
        )
        return (sm, clock, idle, input, power, session)
    }

    func testStartStopAcquiresAndReleasesPowerAssertion() {
        let (sm, _, _, _, power, _) = makeSUT()
        XCTAssertEqual(sm.state, .idle)
        XCTAssertFalse(power.isHeld)

        sm.requestStart()
        XCTAssertEqual(sm.state, .active)
        XCTAssertTrue(sm.isPowerAssertionHeld)
        XCTAssertEqual(power.acquireCount, 1)

        sm.requestStop()
        XCTAssertEqual(sm.state, .idle)
        XCTAssertFalse(sm.isPowerAssertionHeld)
        XCTAssertEqual(power.releaseCount, 1)
    }

    func testPowerAssertionFailureRaisesPlainEnglishNoticeAndStillRuns() {
        let (sm, _, _, _, power, _) = makeSUT()
        power.shouldSucceed = false

        var notices: [UserNotice] = []
        sm.onNoticeRaised = { notices.append($0) }

        sm.requestStart()
        XCTAssertEqual(sm.state, .active)
        XCTAssertFalse(sm.isPowerAssertionHeld)
        XCTAssertEqual(notices.count, 1)
        XCTAssertEqual(notices[0].severity, .warning)
        XCTAssertEqual(notices[0].message, MouseMoverStateMachine.powerAssertionFailedNotice)
    }

    func testNudgeExecutesBalancedRoundTripWithoutSelfYield() {
        let (sm, clock, idle, input, _, _) = makeSUT(randomValues: [140, 0, 50, 140])
        idle.idleSeconds = 60

        sm.requestStart()
        clock.advance(by: 140)

        // First leg executed, second leg waits 50 ms.
        XCTAssertEqual(input.moves.count, 1)
        XCTAssertEqual(sm.state, .active)

        // Simulate macOS updating idle time to 0 right after our self-nudge within guard.
        idle.idleSeconds = 0
        clock.advance(by: 0.05)

        XCTAssertEqual(input.moves.count, 2)
        XCTAssertEqual(input.netDelta.dx, 0)
        XCTAssertEqual(input.netDelta.dy, 0)
        XCTAssertEqual(sm.state, .active)
    }

    func testUserActivityYieldsAndRecoversAfterGracePeriod() {
        let (sm, clock, idle, _, _, _) = makeSUT(randomValues: [140, 140])
        idle.idleSeconds = 30

        sm.requestStart()
        // Advance past absorption guard so user input is detected.
        idle.idleSeconds = 0.05
        clock.advance(by: 1.0)
        XCTAssertEqual(sm.state, .yieldingToUser)

        // Still active user input (< 15 s idle).
        idle.idleSeconds = 10.0
        clock.advance(by: 1.0)
        XCTAssertEqual(sm.state, .yieldingToUser)

        // User stops moving for 15 s -> resumes Active automatically.
        idle.idleSeconds = 15.0
        clock.advance(by: 1.0)
        XCTAssertEqual(sm.state, .active)
    }

    func testSessionLockPausesAndUnlockResumes() {
        let (sm, _, _, _, power, session) = makeSUT()
        sm.requestStart()
        XCTAssertEqual(sm.state, .active)
        XCTAssertTrue(power.isHeld)

        session.lock()
        XCTAssertEqual(sm.state, .paused)
        XCTAssertEqual(sm.pauseReason, .sessionLock)
        XCTAssertFalse(power.isHeld)

        session.unlock()
        XCTAssertEqual(sm.state, .active)
        XCTAssertEqual(sm.pauseReason, .none)
        XCTAssertTrue(power.isHeld)
    }

    func testAutoStopTimerStopsAndRaisesNotice() {
        let settings = UserSettings(autoStopPreset: .oneHour)
        let (sm, clock, idle, _, power, _) = makeSUT(settings: settings)
        idle.idleSeconds = 60

        var notices: [UserNotice] = []
        sm.onNoticeRaised = { notices.append($0) }

        sm.requestStart()
        XCTAssertEqual(sm.state, .active)

        clock.advance(by: 3600)
        XCTAssertEqual(sm.state, .idle)
        XCTAssertFalse(power.isHeld)
        XCTAssertEqual(notices.last?.message, MouseMoverStateMachine.autoStopExpiredNotice)
    }

    func testTutorialRestoresPriorStateAndSettingsSnapshot() {
        let initial = UserSettings(intervalPreset: .every1Minute, autoStopPreset: .twoHours)
        let (sm, _, _, input, power, _) = makeSUT(settings: initial)
        sm.requestStart()
        XCTAssertEqual(sm.state, .active)

        sm.enterTutorial()
        XCTAssertEqual(sm.state, .tutorial)
        XCTAssertFalse(power.isHeld)

        // Settings update ignored during tutorial.
        sm.updateSettings(UserSettings(intervalPreset: .every4Minutes, autoStopPreset: .never))
        XCTAssertEqual(sm.settings.intervalPreset, .every1Minute)

        // Preview nudge runs inside tutorial.
        XCTAssertTrue(sm.runTutorialPreviewNudge())
        XCTAssertEqual(input.moves.count, 1)

        sm.exitTutorial()
        XCTAssertEqual(sm.state, .active)
        XCTAssertTrue(power.isHeld)
        XCTAssertEqual(sm.settings, initial)
    }

    func testPauseAndResumeCycle() {
        let (sm, _, _, _, power, _) = makeSUT()
        sm.requestStart()
        sm.requestPause()
        XCTAssertEqual(sm.state, .paused)
        XCTAssertEqual(sm.pauseReason, .userPaused)
        XCTAssertFalse(power.isHeld)

        sm.requestResume()
        XCTAssertEqual(sm.state, .active)
        XCTAssertEqual(sm.pauseReason, .none)
        XCTAssertTrue(power.isHeld)
    }
}
