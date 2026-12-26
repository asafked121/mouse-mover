import XCTest
@testable import MouseMoverMacCore

final class SettingsValidatorAndStoreTests: XCTestCase {
    func testRoundTripSerialization() throws {
        let original = UserSettings(
            intervalPreset: .every4Minutes,
            autoStopPreset: .twoHours,
            startAtLogin: true,
            hasSeenCloseToMenuBarTip: true,
            hasSeenFirstLaunchTutorial: true
        )

        let json = try SettingsValidator.serializeToString(original)
        let loaded = SettingsValidator.deserializeAndValidate(json)

        XCTAssertEqual(loaded.settings, original)
        XCTAssertFalse(loaded.recoveredToDefaults)
        XCTAssertNil(loaded.noticeMessage)
    }

    func testCorruptJsonRecoversToDefaults() {
        let loaded = SettingsValidator.deserializeAndValidate("{ not valid json")
        XCTAssertEqual(loaded.settings, .default)
        XCTAssertTrue(loaded.recoveredToDefaults)
        XCTAssertEqual(loaded.noticeMessage, SettingsValidator.corruptRecoveryNotice)
    }

    func testUnknownEnumValuesClampSafely() {
        let json = """
        {
          "schemaVersion": 99,
          "intervalPreset": "BogusInterval",
          "autoStopPreset": "ForeverAndEver",
          "startAtLogin": true,
          "hasSeenCloseToMenuBarTip": false,
          "hasSeenFirstLaunchTutorial": true
        }
        """

        let loaded = SettingsValidator.deserializeAndValidate(json)
        XCTAssertTrue(loaded.recoveredToDefaults)
        XCTAssertEqual(loaded.settings.schemaVersion, UserSettings.currentSchemaVersion)
        XCTAssertEqual(loaded.settings.intervalPreset, .every3Minutes)
        XCTAssertEqual(loaded.settings.autoStopPreset, .never)
        XCTAssertTrue(loaded.settings.startAtLogin)
        XCTAssertTrue(loaded.settings.hasSeenFirstLaunchTutorial)
    }

    func testAtomicFileSettingsStoreSaveAndLoad() throws {
        let tempDir = FileManager.default.temporaryDirectory
            .appendingPathComponent("MouseMoverMacTests-\(UUID().uuidString)", isDirectory: true)
        defer { try? FileManager.default.removeItem(at: tempDir) }

        let fileURL = tempDir.appendingPathComponent("settings.json")
        let store = AtomicFileSettingsStore(fileURL: fileURL)

        // Missing file returns defaults cleanly without warning.
        let initial = store.load()
        XCTAssertEqual(initial.settings, .default)
        XCTAssertFalse(initial.recoveredToDefaults)

        let updated = UserSettings(
            intervalPreset: .every1Minute,
            autoStopPreset: .fourHours,
            startAtLogin: false,
            hasSeenCloseToMenuBarTip: true,
            hasSeenFirstLaunchTutorial: true
        )
        XCTAssertTrue(store.save(updated).succeeded)
        XCTAssertEqual(store.load().settings, updated)

        // Overwrite works atomically.
        let updatedAgain = UserSettings(intervalPreset: .every4Minutes)
        XCTAssertTrue(store.save(updatedAgain).succeeded)
        XCTAssertEqual(store.load().settings, updatedAgain)
    }
}
