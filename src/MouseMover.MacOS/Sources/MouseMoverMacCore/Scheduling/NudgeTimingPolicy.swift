import Foundation

/// Gate A-approved timing bounds, jitter ranges, and self-input disambiguation guards.
public enum NudgeTimingPolicy {
    public static let yieldGracePeriod: TimeInterval = 15.0
    public static let absorptionGuard: TimeInterval = 0.5
    public static let idlePollInterval: TimeInterval = 1.0
    public static let inputDetectionTolerance: TimeInterval = 0.25

    public static let normalLegMinDelayMs = 40
    public static let normalLegMaxDelayMs = 80

    public static func jitterRange(for preset: IntervalPreset) -> ClosedRange<Int> {
        switch preset {
        case .every1Minute: return 45...75
        case .every3Minutes: return 140...210
        case .every4Minutes: return 200...255
        }
    }

    public static func autoStopDuration(for preset: AutoStopPreset) -> TimeInterval? {
        switch preset {
        case .never: return nil
        case .oneHour: return 3600.0
        case .twoHours: return 7200.0
        case .fourHours: return 14400.0
        }
    }

    public static func nextNudgeDelay(for preset: IntervalPreset, random: RandomProviderProtocol) -> TimeInterval {
        let range = jitterRange(for: preset)
        let chosen = random.nextInt(in: range)
        let clamped = min(max(chosen, range.lowerBound), range.upperBound)
        return TimeInterval(clamped)
    }
}
