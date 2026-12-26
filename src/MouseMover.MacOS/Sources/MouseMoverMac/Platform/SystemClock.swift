import Foundation
import MouseMoverMacCore

final class SystemClock: ClockProtocol {
    private final class DispatchTimerToken: CancellableToken {
        private let lock = NSLock()
        private var timer: DispatchSourceTimer?

        init(timer: DispatchSourceTimer) {
            self.timer = timer
        }

        func cancel() {
            lock.withLock {
                timer?.cancel()
                timer = nil
            }
        }
    }

    private let queue = DispatchQueue(label: "com.mousemover.clock", qos: .userInitiated)

    var now: Date {
        Date()
    }

    @discardableResult
    func schedule(after delay: TimeInterval, _ action: @escaping () -> Void) -> CancellableToken {
        let timer = DispatchSource.makeTimerSource(queue: queue)
        let safeDelay = max(0, delay)
        timer.schedule(deadline: .now() + safeDelay, leeway: .milliseconds(5))
        let token = DispatchTimerToken(timer: timer)
        timer.setEventHandler {
            token.cancel()
            action()
        }
        timer.resume()
        return token
    }
}

final class SystemRandomProvider: RandomProviderProtocol {
    private let lock = NSLock()
    private var generator = SystemRandomNumberGenerator()

    func nextInt(in range: ClosedRange<Int>) -> Int {
        lock.withLock {
            Int.random(in: range, using: &generator)
        }
    }
}
