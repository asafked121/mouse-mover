import Foundation

/// Safe interval presets below Microsoft Teams' 5-minute Away threshold.
public enum IntervalPreset: String, CaseIterable, Codable, Equatable, Sendable {
    case every1Minute = "Every1Minute"
    case every3Minutes = "Every3Minutes"
    case every4Minutes = "Every4Minutes"

    public var displayName: String {
        switch self {
        case .every1Minute: return "Every 1 minute"
        case .every3Minutes: return "Every 3 minutes (Recommended)"
        case .every4Minutes: return "Every 4 minutes"
        }
    }
}

/// Optional auto-stop timer presets.
public enum AutoStopPreset: String, CaseIterable, Codable, Equatable, Sendable {
    case never = "Never"
    case oneHour = "OneHour"
    case twoHours = "TwoHours"
    case fourHours = "FourHours"

    public var displayName: String {
        switch self {
        case .never: return "Never"
        case .oneHour: return "Stop after 1 hour"
        case .twoHours: return "Stop after 2 hours"
        case .fourHours: return "Stop after 4 hours"
        }
    }
}

/// Immutable, validated user preferences persisted locally as JSON.
public struct UserSettings: Equatable, Sendable {
    public static let currentSchemaVersion = 1

    public static let `default` = UserSettings(
        schemaVersion: currentSchemaVersion,
        intervalPreset: .every3Minutes,
        autoStopPreset: .never,
        startAtLogin: false,
        hasSeenCloseToMenuBarTip: false,
        hasSeenFirstLaunchTutorial: false
    )

    public var schemaVersion: Int
    public var intervalPreset: IntervalPreset
    public var autoStopPreset: AutoStopPreset
    public var startAtLogin: Bool
    public var hasSeenCloseToMenuBarTip: Bool
    public var hasSeenFirstLaunchTutorial: Bool

    public init(
        schemaVersion: Int = UserSettings.currentSchemaVersion,
        intervalPreset: IntervalPreset = .every3Minutes,
        autoStopPreset: AutoStopPreset = .never,
        startAtLogin: Bool = false,
        hasSeenCloseToMenuBarTip: Bool = false,
        hasSeenFirstLaunchTutorial: Bool = false
    ) {
        self.schemaVersion = schemaVersion
        self.intervalPreset = intervalPreset
        self.autoStopPreset = autoStopPreset
        self.startAtLogin = startAtLogin
        self.hasSeenCloseToMenuBarTip = hasSeenCloseToMenuBarTip
        self.hasSeenFirstLaunchTutorial = hasSeenFirstLaunchTutorial
    }
}

public struct SettingsLoadResult: Equatable, Sendable {
    public let settings: UserSettings
    public let recoveredToDefaults: Bool
    public let noticeMessage: String?

    public init(settings: UserSettings, recoveredToDefaults: Bool, noticeMessage: String? = nil) {
        self.settings = settings
        self.recoveredToDefaults = recoveredToDefaults
        self.noticeMessage = noticeMessage
    }
}

public struct SettingsSaveResult: Equatable, Sendable {
    public let succeeded: Bool
    public let errorMessage: String?

    public init(succeeded: Bool, errorMessage: String? = nil) {
        self.succeeded = succeeded
        self.errorMessage = errorMessage
    }
}

public struct StartupChangeResult: Equatable, Sendable {
    public let succeeded: Bool
    public let isEnabled: Bool
    public let errorMessage: String?

    public init(succeeded: Bool, isEnabled: Bool, errorMessage: String? = nil) {
        self.succeeded = succeeded
        self.isEnabled = isEnabled
        self.errorMessage = errorMessage
    }
}
