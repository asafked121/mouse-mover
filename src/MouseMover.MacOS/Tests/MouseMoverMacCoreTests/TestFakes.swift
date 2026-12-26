import Foundation
@testable import MouseMoverMacCore

final class FakeClock: ClockProtocol {
    private final class ScheduledItem: CancellableToken {
        let fireAt: Date
        let sequence: Int
        let action: () -> Void
        var cancelled = false

        init(fireAt: Date, sequence: Int, action: @escaping () -> Void) {
            self.fireAt = fireAt
            self.sequence = sequence
            self.action = action
        }

        func cancel() {
            cancelled = true
        }
    }

    private(set) var now: Date
    private var nextSequence = 0
    private var items: [ScheduledItem] = []

    init(start: Date = Date(timeIntervalSince1970: 1_700_000_000)) {
        self.now = start
    }

    @discardableResult
    func schedule(after delay: TimeInterval, _ action: @escaping () -> Void) -> CancellableToken {
        let safeDelay = max(0, delay)
        let item = ScheduledItem(fireAt: now.addingTimeInterval(safeDelay), sequence: nextSequence, action: action)
        nextSequence += 1
        items.append(item)
        return item
    }

    func advance(by interval: TimeInterval) {
        let target = now.addingTimeInterval(max(0, interval))
        while true {
            items.removeAll { $0.cancelled }
            guard let next = items
                .filter({ $0.fireAt <= target })
                .min(by: { lhs, rhs in
                    if lhs.fireAt != rhs.fireAt { return lhs.fireAt < rhs.fireAt }
                    return lhs.sequence < rhs.sequence
                }) else {
                break
            }

            now = next.fireAt
            next.cancelled = true
            items.removeAll { $0 === next }
            next.action()
        }
        now = target
    }
}

final class FakeRandomProvider: RandomProviderProtocol {
    private var queued: [Int]
    private let fallback: Int

    init(values: [Int] = [], fallback: Int = 0) {
        self.queued = values
        self.fallback = fallback
    }

    func nextInt(in range: ClosedRange<Int>) -> Int {
        let candidate = queued.isEmpty ? fallback : queued.removeFirst()
        return min(max(candidate, range.lowerBound), range.upperBound)
    }
}

final class FakeIdleTimeProvider: IdleTimeProviderProtocol {
    private let clock: FakeClock
    private var lastInputAt: Date

    init(clock: FakeClock, initialIdleSeconds: TimeInterval = 30.0) {
        self.clock = clock
        self.lastInputAt = clock.now.addingTimeInterval(-initialIdleSeconds)
    }

    var idleSeconds: TimeInterval {
        get { max(0, clock.now.timeIntervalSince(lastInputAt)) }
        set { lastInputAt = clock.now.addingTimeInterval(-max(0, newValue)) }
    }

    func recordUserInput() {
        lastInputAt = clock.now
    }

    func secondsSinceLastInput() -> TimeInterval {
        idleSeconds
    }
}

final class FakeInputSimulator: InputSimulatorProtocol {
    var hasAccessibilityPermission: Bool = true
    var shouldSucceed: Bool = true
    private(set) var moves: [(dx: Int, dy: Int)] = []

    var netDelta: (dx: Int, dy: Int) {
        moves.reduce((0, 0)) { ($0.0 + $1.dx, $0.1 + $1.dy) }
    }

    func moveRelative(dx: Int, dy: Int) -> Bool {
        moves.append((dx, dy))
        return shouldSucceed
    }

    func clearMoves() {
        moves.removeAll()
    }
}

final class FakePowerAssertion: PowerAssertionProtocol {
    var shouldSucceed: Bool = true
    private(set) var acquireCount = 0
    private(set) var releaseCount = 0
    private(set) var isHeld = false

    func acquireKeepAwake() -> Bool {
        acquireCount += 1
        if shouldSucceed {
            isHeld = true
            return true
        }
        return false
    }

    func release() {
        releaseCount += 1
        isHeld = false
    }
}

final class FakeSessionMonitor: SessionStateMonitorProtocol {
    var isSessionLocked: Bool = false
    var onSessionLocked: (() -> Void)?
    var onSessionUnlocked: (() -> Void)?

    func lock() {
        isSessionLocked = true
        onSessionLocked?()
    }

    func unlock() {
        isSessionLocked = false
        onSessionUnlocked?()
    }
}
