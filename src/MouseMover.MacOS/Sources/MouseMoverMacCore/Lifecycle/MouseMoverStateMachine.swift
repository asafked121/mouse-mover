import Foundation

public enum AppLifecycleState: String, Equatable, Sendable {
    case idle
    case active
    case yieldingToUser
    case paused
    case tutorial
}

public enum PauseReason: String, Equatable, Sendable {
    case none
    case userPaused
    case sessionLock
}

public enum NoticeSeverity: String, Equatable, Sendable {
    case info
    case warning
}

public struct UserNotice: Equatable, Sendable {
    public let severity: NoticeSeverity
    public let message: String

    public init(severity: NoticeSeverity, message: String) {
        self.severity = severity
        self.message = message
    }
}

public struct StateChange: Equatable, Sendable {
    public let previousState: AppLifecycleState
    public let currentState: AppLifecycleState
    public let pauseReason: PauseReason

    public init(previousState: AppLifecycleState, currentState: AppLifecycleState, pauseReason: PauseReason) {
        self.previousState = previousState
        self.currentState = currentState
        self.pauseReason = pauseReason
    }
}

/// Explicit finite state machine owning lifecycle transitions, sleep-assertion ownership,
/// jittered nudge scheduling, Auto-Stop countdown, screen lock/unlock handling, and
/// hook-free self-input disambiguation.
public final class MouseMoverStateMachine {
    public static let autoStopExpiredNotice =
        "Mouse Mover stopped automatically because your timer finished."

    public static let powerAssertionFailedNotice =
        "macOS couldn't keep the display awake right now. Gentle nudges will still run."

    private let inputSimulator: InputSimulatorProtocol
    private let idleTime: IdleTimeProviderProtocol
    private let powerAssertion: PowerAssertionProtocol
    private let clock: ClockProtocol
    private let random: RandomProviderProtocol
    private let sessionMonitor: SessionStateMonitorProtocol
    private let motionGenerator = MotionPatternGenerator()

    private let lock = NSLock()

    private var _settings: UserSettings
    private var _state: AppLifecycleState = .idle
    private var _pauseReason: PauseReason = .none
    private var preTutorialState: AppLifecycleState?
    private var preTutorialSettings: UserSettings?

    private var powerAssertionHeld = false
    private var disposed = false

    private var nudgeTimer: CancellableToken?
    private var pollTimer: CancellableToken?
    private var autoStopTimer: CancellableToken?
    private var motionStepTimer: CancellableToken?

    private var _nextNudgeAt: Date?
    private var _autoStopDeadline: Date?
    private var absorptionGuardUntil: Date?
    private var trackedLastInputAt: Date?

    public var onStateChanged: ((StateChange) -> Void)?
    public var onNoticeRaised: ((UserNotice) -> Void)?

    public init(
        inputSimulator: InputSimulatorProtocol,
        idleTime: IdleTimeProviderProtocol,
        powerAssertion: PowerAssertionProtocol,
        clock: ClockProtocol,
        random: RandomProviderProtocol,
        sessionMonitor: SessionStateMonitorProtocol,
        initialSettings: UserSettings = .default
    ) {
        self.inputSimulator = inputSimulator
        self.idleTime = idleTime
        self.powerAssertion = powerAssertion
        self.clock = clock
        self.random = random
        self.sessionMonitor = sessionMonitor
        self._settings = SettingsValidator.clamp(initialSettings)

        self.sessionMonitor.onSessionLocked = { [weak self] in
            self?.handleSessionLocked()
        }
        self.sessionMonitor.onSessionUnlocked = { [weak self] in
            self?.handleSessionUnlocked()
        }
    }

    deinit {
        dispose()
    }

    public var state: AppLifecycleState {
        lock.withLock { _state }
    }

    public var pauseReason: PauseReason {
        lock.withLock { _pauseReason }
    }

    public var settings: UserSettings {
        lock.withLock { _settings }
    }

    public var nextNudgeAt: Date? {
        lock.withLock { _nextNudgeAt }
    }

    public var autoStopDeadline: Date? {
        lock.withLock { _autoStopDeadline }
    }

    public var isPowerAssertionHeld: Bool {
        lock.withLock { powerAssertionHeld }
    }

    public func updateSettings(_ newSettings: UserSettings) {
        let clamped = SettingsValidator.clamp(newSettings)
        lock.withLock {
            guard !disposed, _state != .tutorial else { return }

            let intervalChanged = _settings.intervalPreset != clamped.intervalPreset
            let autoStopChanged = _settings.autoStopPreset != clamped.autoStopPreset
            _settings = clamped

            if _state == .active && intervalChanged {
                scheduleNextNudgeLocked()
            }

            if (_state == .active || _state == .yieldingToUser) && autoStopChanged {
                configureAutoStopLocked(resetDeadline: true)
            }
        }
    }

    public func requestStart() {
        var change: StateChange?
        var notice: UserNotice?

        lock.withLock {
            guard !disposed, _state != .active, _state != .tutorial else { return }

            if sessionMonitor.isSessionLocked {
                releasePowerAssertionLocked()
                cancelAllTimersLocked()
                change = transitionLocked(to: .paused, pauseReason: .sessionLock)
            } else {
                notice = acquirePowerAssertionLocked()
                configureAutoStopLocked(resetDeadline: true)
                recordTrackedInputLocked(atSelfNudge: false)
                change = transitionLocked(to: .active, pauseReason: .none)
                scheduleNextNudgeLocked()
                scheduleNextPollLocked()
            }
        }

        raiseNotifications(change: change, notice: notice)
    }

    public func requestStop() {
        var change: StateChange?

        lock.withLock {
            guard !disposed, _state != .idle, _state != .tutorial else { return }

            cancelAllTimersLocked()
            _autoStopDeadline = nil
            trackedLastInputAt = nil
            absorptionGuardUntil = nil
            releasePowerAssertionLocked()
            change = transitionLocked(to: .idle, pauseReason: .none)
        }

        raiseNotifications(change: change, notice: nil)
    }

    public func requestPause() {
        var change: StateChange?

        lock.withLock {
            guard !disposed, _state != .paused, _state != .tutorial else { return }

            cancelNudgeAndPollLocked()
            cancelAutoStopLocked()
            _autoStopDeadline = nil
            trackedLastInputAt = nil
            absorptionGuardUntil = nil
            releasePowerAssertionLocked()
            change = transitionLocked(to: .paused, pauseReason: .userPaused)
        }

        raiseNotifications(change: change, notice: nil)
    }

    public func requestResume() {
        let shouldStart = lock.withLock { !disposed && _state == .paused }
        if shouldStart {
            requestStart()
        }
    }

    public func enterTutorial() {
        var change: StateChange?

        lock.withLock {
            guard !disposed, _state != .tutorial else { return }

            preTutorialState = _state
            preTutorialSettings = _settings

            cancelAllTimersLocked()
            _autoStopDeadline = nil
            trackedLastInputAt = nil
            absorptionGuardUntil = nil
            releasePowerAssertionLocked()

            change = transitionLocked(to: .tutorial, pauseReason: .none)
        }

        raiseNotifications(change: change, notice: nil)
    }

    public func exitTutorial() {
        var change: StateChange?
        var notice: UserNotice?

        lock.withLock {
            guard !disposed, _state == .tutorial else { return }

            cancelMotionStepTimerLocked()

            let priorState = preTutorialState ?? .idle
            _settings = preTutorialSettings ?? _settings
            preTutorialState = nil
            preTutorialSettings = nil

            switch priorState {
            case .active, .yieldingToUser:
                if sessionMonitor.isSessionLocked {
                    releasePowerAssertionLocked()
                    change = transitionLocked(to: .paused, pauseReason: .sessionLock)
                } else {
                    notice = acquirePowerAssertionLocked()
                    configureAutoStopLocked(resetDeadline: true)
                    recordTrackedInputLocked(atSelfNudge: false)
                    change = transitionLocked(to: .active, pauseReason: .none)
                    scheduleNextNudgeLocked()
                    scheduleNextPollLocked()
                }
            case .paused:
                releasePowerAssertionLocked()
                change = transitionLocked(to: .paused, pauseReason: .userPaused)
            case .idle, .tutorial:
                releasePowerAssertionLocked()
                change = transitionLocked(to: .idle, pauseReason: .none)
            }
        }

        raiseNotifications(change: change, notice: notice)
    }

    @discardableResult
    public func runTutorialPreviewNudge() -> Bool {
        let steps: [MotionStep]? = lock.withLock {
            guard !disposed, _state == .tutorial else { return nil }
            cancelMotionStepTimerLocked()
            return MotionPatternGenerator.createTutorialPreviewNudge()
        }

        guard let steps else { return false }
        executeMotionSteps(steps, stepIndex: 0, expectedState: .tutorial, isNormalNudge: false)
        return true
    }

    public func dispose() {
        lock.withLock {
            guard !disposed else { return }
            disposed = true
            sessionMonitor.onSessionLocked = nil
            sessionMonitor.onSessionUnlocked = nil
            cancelAllTimersLocked()
            releasePowerAssertionLocked()
            _state = .idle
            _pauseReason = .none
        }
    }

    private func handleSessionLocked() {
        var change: StateChange?

        lock.withLock {
            guard !disposed else { return }
            guard _state == .active || _state == .yieldingToUser else { return }

            cancelAllTimersLocked()
            trackedLastInputAt = nil
            absorptionGuardUntil = nil
            releasePowerAssertionLocked()
            change = transitionLocked(to: .paused, pauseReason: .sessionLock)
        }

        raiseNotifications(change: change, notice: nil)
    }

    private func handleSessionUnlocked() {
        var change: StateChange?
        var notice: UserNotice?

        lock.withLock {
            guard !disposed else { return }
            guard _state == .paused, _pauseReason == .sessionLock else { return }

            notice = acquirePowerAssertionLocked()
            configureAutoStopLocked(resetDeadline: false)
            recordTrackedInputLocked(atSelfNudge: false)
            change = transitionLocked(to: .active, pauseReason: .none)
            scheduleNextNudgeLocked()
            scheduleNextPollLocked()
        }

        raiseNotifications(change: change, notice: notice)
    }

    private func handleNudgeTimerFired() {
        var change: StateChange?
        var stepsToRun: [MotionStep]?

        lock.withLock {
            guard !disposed, _state == .active else { return }

            nudgeTimer = nil
            _nextNudgeAt = nil

            let elapsed = idleTime.secondsSinceLastInput()
            if elapsed < NudgeTimingPolicy.yieldGracePeriod {
                change = transitionLocked(to: .yieldingToUser, pauseReason: .none)
            } else {
                stepsToRun = motionGenerator.createNormalNudge(random: random)
            }
        }

        raiseNotifications(change: change, notice: nil)

        if let stepsToRun {
            executeMotionSteps(stepsToRun, stepIndex: 0, expectedState: .active, isNormalNudge: true)
        }
    }

    private func executeMotionSteps(
        _ steps: [MotionStep],
        stepIndex: Int,
        expectedState: AppLifecycleState,
        isNormalNudge: Bool
    ) {
        let step: MotionStep? = lock.withLock {
            guard !disposed, _state == expectedState, stepIndex < steps.count else { return nil }
            return steps[stepIndex]
        }
        guard let step else { return }

        let moved = inputSimulator.moveRelative(dx: step.dx, dy: step.dy)

        var shouldRunNextImmediately = false
        lock.withLock {
            guard !disposed, _state == expectedState else { return }

            if isNormalNudge && moved {
                recordTrackedInputLocked(atSelfNudge: true)
            }

            let nextIndex = stepIndex + 1
            if nextIndex < steps.count {
                if step.delayAfter > 0 {
                    motionStepTimer?.cancel()
                    motionStepTimer = clock.schedule(after: step.delayAfter) { [weak self] in
                        self?.executeMotionSteps(
                            steps,
                            stepIndex: nextIndex,
                            expectedState: expectedState,
                            isNormalNudge: isNormalNudge
                        )
                    }
                } else {
                    shouldRunNextImmediately = true
                }
            } else {
                motionStepTimer = nil
                if isNormalNudge {
                    recordTrackedInputLocked(atSelfNudge: moved)
                    scheduleNextNudgeLocked()
                }
            }
        }

        if shouldRunNextImmediately {
            executeMotionSteps(steps, stepIndex: stepIndex + 1, expectedState: expectedState, isNormalNudge: isNormalNudge)
        }
    }

    private func handleIdlePollFired() {
        var change: StateChange?

        lock.withLock {
            guard !disposed, _state == .active || _state == .yieldingToUser else { return }
            pollTimer = nil

            let now = clock.now
            let elapsed = max(0, idleTime.secondsSinceLastInput())
            let estimatedLastInput = now.addingTimeInterval(-elapsed)

            if _state == .active {
                let pastGuard = absorptionGuardUntil == nil || now >= absorptionGuardUntil!
                if pastGuard, let tracked = trackedLastInputAt,
                   estimatedLastInput.timeIntervalSince(tracked) > NudgeTimingPolicy.inputDetectionTolerance {
                    cancelNudgeAndMotionTimersLocked()
                    trackedLastInputAt = estimatedLastInput
                    change = transitionLocked(to: .yieldingToUser, pauseReason: .none)
                }
            } else if _state == .yieldingToUser {
                if elapsed >= NudgeTimingPolicy.yieldGracePeriod && !sessionMonitor.isSessionLocked {
                    trackedLastInputAt = estimatedLastInput
                    absorptionGuardUntil = now.addingTimeInterval(NudgeTimingPolicy.absorptionGuard)
                    change = transitionLocked(to: .active, pauseReason: .none)
                    scheduleNextNudgeLocked()
                }
            }

            scheduleNextPollLocked()
        }

        raiseNotifications(change: change, notice: nil)
    }

    private func handleAutoStopFired() {
        var change: StateChange?
        var notice: UserNotice?

        lock.withLock {
            guard !disposed, _state == .active || _state == .yieldingToUser else { return }

            cancelAllTimersLocked()
            _autoStopDeadline = nil
            trackedLastInputAt = nil
            absorptionGuardUntil = nil
            releasePowerAssertionLocked()
            change = transitionLocked(to: .idle, pauseReason: .none)
            notice = UserNotice(severity: .info, message: Self.autoStopExpiredNotice)
        }

        raiseNotifications(change: change, notice: notice)
    }

    private func recordTrackedInputLocked(atSelfNudge: Bool) {
        let now = clock.now
        if atSelfNudge {
            trackedLastInputAt = now
        } else {
            let elapsed = max(0, idleTime.secondsSinceLastInput())
            trackedLastInputAt = now.addingTimeInterval(-elapsed)
        }
        absorptionGuardUntil = now.addingTimeInterval(NudgeTimingPolicy.absorptionGuard)
    }

    private func configureAutoStopLocked(resetDeadline: Bool) {
        cancelAutoStopLocked()

        guard let duration = NudgeTimingPolicy.autoStopDuration(for: _settings.autoStopPreset) else {
            _autoStopDeadline = nil
            return
        }

        if resetDeadline || _autoStopDeadline == nil {
            _autoStopDeadline = clock.now.addingTimeInterval(duration)
        }

        let remaining = max(0, _autoStopDeadline!.timeIntervalSince(clock.now))
        autoStopTimer = clock.schedule(after: remaining) { [weak self] in
            self?.handleAutoStopFired()
        }
    }

    private func scheduleNextNudgeLocked() {
        nudgeTimer?.cancel()
        let delay = NudgeTimingPolicy.nextNudgeDelay(for: _settings.intervalPreset, random: random)
        _nextNudgeAt = clock.now.addingTimeInterval(delay)
        nudgeTimer = clock.schedule(after: delay) { [weak self] in
            self?.handleNudgeTimerFired()
        }
    }

    private func scheduleNextPollLocked() {
        pollTimer?.cancel()
        pollTimer = clock.schedule(after: NudgeTimingPolicy.idlePollInterval) { [weak self] in
            self?.handleIdlePollFired()
        }
    }

    private func acquirePowerAssertionLocked() -> UserNotice? {
        if powerAssertionHeld {
            return nil
        }

        if powerAssertion.acquireKeepAwake() {
            powerAssertionHeld = true
            return nil
        }

        powerAssertionHeld = false
        return UserNotice(severity: .warning, message: Self.powerAssertionFailedNotice)
    }

    private func releasePowerAssertionLocked() {
        guard powerAssertionHeld else { return }
        powerAssertion.release()
        powerAssertionHeld = false
    }

    private func cancelAllTimersLocked() {
        cancelNudgeAndPollLocked()
        cancelAutoStopLocked()
    }

    private func cancelNudgeAndPollLocked() {
        cancelNudgeAndMotionTimersLocked()
        pollTimer?.cancel()
        pollTimer = nil
    }

    private func cancelNudgeAndMotionTimersLocked() {
        nudgeTimer?.cancel()
        nudgeTimer = nil
        _nextNudgeAt = nil
        cancelMotionStepTimerLocked()
    }

    private func cancelMotionStepTimerLocked() {
        motionStepTimer?.cancel()
        motionStepTimer = nil
    }

    private func cancelAutoStopLocked() {
        autoStopTimer?.cancel()
        autoStopTimer = nil
    }

    private func transitionLocked(to nextState: AppLifecycleState, pauseReason nextReason: PauseReason) -> StateChange {
        let previous = _state
        _state = nextState
        _pauseReason = nextReason
        return StateChange(previousState: previous, currentState: nextState, pauseReason: nextReason)
    }

    private func raiseNotifications(change: StateChange?, notice: UserNotice?) {
        if let change {
            onStateChanged?(change)
        }
        if let notice {
            onNoticeRaised?(notice)
        }
    }
}
