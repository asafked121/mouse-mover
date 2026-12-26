import Foundation

/// Strict JSON serializer, validator, and clamper for UserSettings.
public enum SettingsValidator {
    public static let corruptRecoveryNotice =
        "Your saved settings couldn't be read, so we reset them to safe defaults."

    private struct UserSettingsDTO: Codable {
        let schemaVersion: Int?
        let intervalPreset: String?
        let autoStopPreset: String?
        let startAtLogin: Bool?
        let hasSeenCloseToMenuBarTip: Bool?
        let hasSeenFirstLaunchTutorial: Bool?
    }

    public static func serialize(_ settings: UserSettings) throws -> Data {
        let clamped = clamp(settings)
        let dto = UserSettingsDTO(
            schemaVersion: UserSettings.currentSchemaVersion,
            intervalPreset: clamped.intervalPreset.rawValue,
            autoStopPreset: clamped.autoStopPreset.rawValue,
            startAtLogin: clamped.startAtLogin,
            hasSeenCloseToMenuBarTip: clamped.hasSeenCloseToMenuBarTip,
            hasSeenFirstLaunchTutorial: clamped.hasSeenFirstLaunchTutorial
        )
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        return try encoder.encode(dto)
    }

    public static func serializeToString(_ settings: UserSettings) throws -> String {
        let data = try serialize(settings)
        return String(decoding: data, as: UTF8.self)
    }

    public static func deserializeAndValidate(_ json: String?) -> SettingsLoadResult {
        guard let json, !json.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              let data = json.data(using: .utf8) else {
            return SettingsLoadResult(
                settings: .default,
                recoveredToDefaults: true,
                noticeMessage: corruptRecoveryNotice
            )
        }
        return deserializeAndValidate(data)
    }

    public static func deserializeAndValidate(_ data: Data) -> SettingsLoadResult {
        guard !data.isEmpty else {
            return SettingsLoadResult(
                settings: .default,
                recoveredToDefaults: true,
                noticeMessage: corruptRecoveryNotice
            )
        }

        let decoder = JSONDecoder()
        let dto: UserSettingsDTO
        do {
            dto = try decoder.decode(UserSettingsDTO.self, from: data)
        } catch {
            return SettingsLoadResult(
                settings: .default,
                recoveredToDefaults: true,
                noticeMessage: corruptRecoveryNotice
            )
        }

        var hadInvalidValue = false

        if dto.schemaVersion != UserSettings.currentSchemaVersion {
            hadInvalidValue = true
        }

        let interval: IntervalPreset
        if let rawInterval = dto.intervalPreset, let parsed = IntervalPreset(rawValue: rawInterval) {
            interval = parsed
        } else {
            interval = UserSettings.default.intervalPreset
            hadInvalidValue = true
        }

        let autoStop: AutoStopPreset
        if let rawAutoStop = dto.autoStopPreset, let parsed = AutoStopPreset(rawValue: rawAutoStop) {
            autoStop = parsed
        } else {
            autoStop = UserSettings.default.autoStopPreset
            hadInvalidValue = true
        }

        let validated = UserSettings(
            schemaVersion: UserSettings.currentSchemaVersion,
            intervalPreset: interval,
            autoStopPreset: autoStop,
            startAtLogin: dto.startAtLogin ?? false,
            hasSeenCloseToMenuBarTip: dto.hasSeenCloseToMenuBarTip ?? false,
            hasSeenFirstLaunchTutorial: dto.hasSeenFirstLaunchTutorial ?? false
        )

        return SettingsLoadResult(
            settings: validated,
            recoveredToDefaults: hadInvalidValue,
            noticeMessage: hadInvalidValue ? corruptRecoveryNotice : nil
        )
    }

    public static func clamp(_ settings: UserSettings) -> UserSettings {
        UserSettings(
            schemaVersion: UserSettings.currentSchemaVersion,
            intervalPreset: settings.intervalPreset,
            autoStopPreset: settings.autoStopPreset,
            startAtLogin: settings.startAtLogin,
            hasSeenCloseToMenuBarTip: settings.hasSeenCloseToMenuBarTip,
            hasSeenFirstLaunchTutorial: settings.hasSeenFirstLaunchTutorial
        )
    }
}

/// Persists validated settings atomically via a temp sibling file inside the app directory.
public final class AtomicFileSettingsStore: SettingsStoreProtocol {
    public static let saveFailedNotice =
        "Your settings couldn't be saved right now, so they will apply for this session."

    public let fileURL: URL
    private let fileManager: FileManager

    public init(fileURL: URL, fileManager: FileManager = .default) {
        self.fileURL = fileURL
        self.fileManager = fileManager
    }

    public func load() -> SettingsLoadResult {
        guard fileManager.fileExists(atPath: fileURL.path) else {
            return SettingsLoadResult(settings: .default, recoveredToDefaults: false, noticeMessage: nil)
        }

        do {
            let data = try Data(contentsOf: fileURL)
            return SettingsValidator.deserializeAndValidate(data)
        } catch {
            return SettingsLoadResult(
                settings: .default,
                recoveredToDefaults: true,
                noticeMessage: SettingsValidator.corruptRecoveryNotice
            )
        }
    }

    public func save(_ settings: UserSettings) -> SettingsSaveResult {
        let directory = fileURL.deletingLastPathComponent()
        let tempURL = directory.appendingPathComponent(".\(fileURL.lastPathComponent).\(UUID().uuidString).tmp")

        do {
            try fileManager.createDirectory(at: directory, withIntermediateDirectories: true)
            let data = try SettingsValidator.serialize(settings)
            try data.write(to: tempURL, options: [.withoutOverwriting])

            if fileManager.fileExists(atPath: fileURL.path) {
                _ = try fileManager.replaceItemAt(fileURL, withItemAt: tempURL)
            } else {
                try fileManager.moveItem(at: tempURL, to: fileURL)
            }

            return SettingsSaveResult(succeeded: true)
        } catch {
            try? fileManager.removeItem(at: tempURL)
            return SettingsSaveResult(succeeded: false, errorMessage: Self.saveFailedNotice)
        }
    }
}
