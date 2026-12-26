import Combine
import Foundation
import MouseMoverMacCore
import SwiftUI

@MainActor
final class MainViewModel: ObservableObject {
    private let stateMachine: MouseMoverStateMachine
    private let tutorial: TutorialController
    private let settingsStore: SettingsStoreProtocol
    private let startupManager: StartupManagerProtocol
    private let inputSimulator: MacInputSimulator
    private let updateService: UpdateServiceProtocol
    private let requestQuitForUpdate: () -> Void
    private let logger: RollingFileLogger
    private let currentVersion: SemanticVersion

    @Published private(set) var currentState: AppLifecycleState
    @Published private(set) var pauseReason: PauseReason
    @Published var settings: UserSettings
    @Published private(set) var noticeMessage: String?
    @Published private(set) var noticeSeverity: NoticeSeverity = .info
    @Published private(set) var hasAccessibilityPermission: Bool

    @Published private(set) var availableUpdate: UpdateReleaseInfo?
    @Published private(set) var updatePromptMessage: String?
    @Published private(set) var isCheckingForUpdates = false
    @Published private(set) var isDownloadingUpdate = false

    @Published private(set) var isTutorialActive = false
    @Published private(set) var tutorialStepIndex = 0
    @Published private(set) var interactiveStepCompleted = false

    var onLifecycleStateChanged: ((AppLifecycleState) -> Void)?

    init(
        stateMachine: MouseMoverStateMachine,
        tutorial: TutorialController,
        settingsStore: SettingsStoreProtocol,
        startupManager: StartupManagerProtocol,
        inputSimulator: MacInputSimulator,
        updateService: UpdateServiceProtocol,
        requestQuitForUpdate: @escaping () -> Void,
        logger: RollingFileLogger,
        currentVersion: SemanticVersion,
        initialLoad: SettingsLoadResult
    ) {
        self.stateMachine = stateMachine
        self.tutorial = tutorial
        self.settingsStore = settingsStore
        self.startupManager = startupManager
        self.inputSimulator = inputSimulator
        self.updateService = updateService
        self.requestQuitForUpdate = requestQuitForUpdate
        self.logger = logger
        self.currentVersion = currentVersion

        let actualStartup = startupManager.isEnabled()
        var merged = initialLoad.settings
        merged.startAtLogin = actualStartup
        self.settings = merged
        self.stateMachine.updateSettings(merged)

        self.currentState = stateMachine.state
        self.pauseReason = stateMachine.pauseReason
        self.noticeMessage = initialLoad.noticeMessage
        self.noticeSeverity = initialLoad.recoveredToDefaults ? .warning : .info
        self.hasAccessibilityPermission = inputSimulator.hasAccessibilityPermission

        self.stateMachine.onStateChanged = { [weak self] change in
            Task { @MainActor [weak self] in
                guard let self else { return }
                self.currentState = change.currentState
                self.pauseReason = change.pauseReason
                self.onLifecycleStateChanged?(change.currentState)
                self.logger.info("State changed: \(change.previousState.rawValue) -> \(change.currentState.rawValue)")
            }
        }

        self.stateMachine.onNoticeRaised = { [weak self] notice in
            Task { @MainActor [weak self] in
                guard let self else { return }
                self.noticeMessage = notice.message
                self.noticeSeverity = notice.severity
            }
        }
    }

    var currentVersionText: String { "v\(currentVersion)" }

    var isActiveOrYielding: Bool {
        currentState == .active || currentState == .yieldingToUser
    }

    var showFirstLaunchBanner: Bool {
        !settings.hasSeenFirstLaunchTutorial && !isTutorialActive
    }

    var statusText: String {
        switch currentState {
        case .active: return "Running"
        case .yieldingToUser: return "Waiting while you work"
        case .paused: return "Paused"
        case .tutorial: return "Tutorial"
        case .idle: return "Stopped"
        }
    }

    var statusSymbol: String {
        switch currentState {
        case .active: return "play.circle.fill"
        case .yieldingToUser: return "hand.raised.circle.fill"
        case .paused: return "pause.circle.fill"
        case .tutorial: return "sparkles"
        case .idle: return "stop.circle.fill"
        }
    }

    var statusColor: Color {
        switch currentState {
        case .active: return .green
        case .yieldingToUser: return .orange
        case .paused: return .yellow
        case .tutorial: return .accentColor
        case .idle: return .secondary
        }
    }

    var primaryButtonText: String {
        switch currentState {
        case .active, .yieldingToUser: return "Stop"
        case .paused: return "Resume"
        case .idle, .tutorial: return "Start"
        }
    }

    var primaryButtonSymbol: String {
        switch currentState {
        case .active, .yieldingToUser: return "stop.fill"
        default: return "play.fill"
        }
    }

    var primaryButtonAccessibilityLabel: String {
        switch currentState {
        case .active, .yieldingToUser: return "Stop keeping Mac awake"
        case .paused: return "Resume keeping Mac awake"
        case .idle, .tutorial: return "Start keeping Mac awake"
        }
    }

    var helperSubtitle: String {
        switch currentState {
        case .active: return "Keeping your Mac awake with gentle nudges."
        case .yieldingToUser: return "Stepping aside while you use your mouse or keyboard."
        case .paused:
            return pauseReason == .sessionLock
                ? "Paused while your screen is locked. Resumes when you unlock."
                : "Paused. Click Resume whenever you're ready."
        case .tutorial: return "Follow the steps to learn how Mouse Mover works."
        case .idle: return "Click Start to keep your Mac awake and Teams Available."
        }
    }

    var menuBarTooltip: String {
        "Mouse Mover — \(statusText)"
    }

    var menuBarToggleTitle: String {
        switch currentState {
        case .active, .yieldingToUser: return "Pause"
        case .paused: return "Resume"
        default: return "Start"
        }
    }

    var currentTutorialStep: TutorialStepDefinition {
        tutorial.steps[tutorialStepIndex]
    }

    var canGoBackInTutorial: Bool {
        tutorial.canGoBack
    }

    var isLastTutorialStep: Bool {
        tutorial.isLastStep
    }

    var checkUpdatesButtonTitle: String {
        isCheckingForUpdates ? "Checking..." : "Check for updates"
    }

    func refreshAccessibilityPermission() {
        hasAccessibilityPermission = inputSimulator.hasAccessibilityPermission
    }

    func requestAccessibilityPermission() {
        inputSimulator.requestAccessibilityPermissionAndOpenSettings()
    }

    func togglePrimaryAction() {
        refreshAccessibilityPermission()
        switch currentState {
        case .active, .yieldingToUser:
            stateMachine.requestStop()
        case .paused:
            stateMachine.requestResume()
        case .idle:
            stateMachine.requestStart()
        case .tutorial:
            runTutorialPreview()
        }
    }

    func togglePauseResumeOrStart() {
        refreshAccessibilityPermission()
        switch currentState {
        case .active, .yieldingToUser:
            stateMachine.requestPause()
        case .paused:
            stateMachine.requestResume()
        case .idle:
            stateMachine.requestStart()
        case .tutorial:
            break
        }
    }

    func setIntervalPreset(_ preset: IntervalPreset) {
        guard settings.intervalPreset != preset else { return }
        settings.intervalPreset = preset
        stateMachine.updateSettings(settings)
        persistSettings()
    }

    func setAutoStopPreset(_ preset: AutoStopPreset) {
        guard settings.autoStopPreset != preset else { return }
        settings.autoStopPreset = preset
        stateMachine.updateSettings(settings)
        persistSettings()
    }

    func setStartAtLogin(_ enabled: Bool) {
        let result = startupManager.setEnabled(enabled)
        settings.startAtLogin = result.isEnabled
        if !result.succeeded, let error = result.errorMessage {
            noticeMessage = error
            noticeSeverity = .warning
        } else {
            stateMachine.updateSettings(settings)
            persistSettings()
        }
    }

    func markCloseToMenuBarTipSeen() {
        guard !settings.hasSeenCloseToMenuBarTip else { return }
        settings.hasSeenCloseToMenuBarTip = true
        persistSettings()
    }

    func dismissNotice() {
        noticeMessage = nil
    }

    func startTutorial() {
        let priorState = stateMachine.state
        if !settings.hasSeenFirstLaunchTutorial {
            settings.hasSeenFirstLaunchTutorial = true
            persistSettings()
        }
        tutorial.start(currentSettings: settings, priorState: priorState)
        stateMachine.enterTutorial()
        syncTutorialState()
    }

    func dismissFirstLaunchTutorial() {
        settings.hasSeenFirstLaunchTutorial = true
        persistSettings()
    }

    func runTutorialPreview() {
        _ = stateMachine.runTutorialPreviewNudge()
        tutorial.markInteractiveStepCompleted()
        syncTutorialState()
    }

    func tutorialBack() {
        _ = tutorial.back()
        syncTutorialState()
    }

    func tutorialNext() {
        let stillActive = tutorial.next()
        if stillActive {
            syncTutorialState()
        } else {
            finishTutorial()
        }
    }

    func exitTutorial() {
        _ = tutorial.skip()
        finishTutorial()
    }

    func checkForUpdates(silentIfUpToDateOrFailed: Bool) async {
        guard !isCheckingForUpdates, !isDownloadingUpdate else { return }
        isCheckingForUpdates = true
        defer { isCheckingForUpdates = false }

        let result = await updateService.checkForUpdates(currentVersion: currentVersion)
        switch result.status {
        case .updateAvailable:
            availableUpdate = result.availableRelease
            updatePromptMessage = result.plainEnglishMessage
            logger.info("Update available: v\(result.availableRelease?.version.description ?? "unknown")")
        case .upToDate:
            if !silentIfUpToDateOrFailed {
                noticeMessage = result.plainEnglishMessage
                noticeSeverity = .info
            }
        case .failed:
            if !silentIfUpToDateOrFailed {
                noticeMessage = result.plainEnglishMessage
                noticeSeverity = .warning
            }
        }
    }

    func installAvailableUpdate() async {
        guard let release = availableUpdate, !isDownloadingUpdate else { return }
        isDownloadingUpdate = true
        defer { isDownloadingUpdate = false }

        let result = await updateService.downloadAndVerifyInstaller(release: release)
        if result.succeeded, let path = result.verifiedFilePath {
            logger.info("Verified macOS update downloaded; installing automatically.")
            let installResult = await updateService.installVerifiedUpdate(at: path)
            switch installResult.outcome {
            case .relaunching:
                logger.info("App bundle replaced; relaunching updated version.")
                noticeMessage = installResult.plainEnglishMessage
                noticeSeverity = .info
                availableUpdate = nil
                updatePromptMessage = nil
                requestQuitForUpdate()
            case .openedInstallerManually:
                noticeMessage = installResult.plainEnglishMessage
                noticeSeverity = .info
                availableUpdate = nil
                updatePromptMessage = nil
            case .failed:
                noticeMessage = installResult.plainEnglishMessage ?? "Couldn't install the update automatically."
                noticeSeverity = .warning
            }
        } else {
            noticeMessage = result.plainEnglishError ?? "Couldn't download the update right now."
            noticeSeverity = .warning
        }
    }

    func dismissAvailableUpdate() {
        guard !isDownloadingUpdate else { return }
        availableUpdate = nil
        updatePromptMessage = nil
    }

    func shutdown() {
        stateMachine.dispose()
        logger.info("Application shutting down cleanly.")
    }

    private func finishTutorial() {
        stateMachine.exitTutorial()
        settings = stateMachine.settings
        syncTutorialState()
    }

    private func syncTutorialState() {
        isTutorialActive = tutorial.isActive
        tutorialStepIndex = tutorial.stepIndex
        interactiveStepCompleted = tutorial.interactiveStepCompleted
    }

    private func persistSettings() {
        let result = settingsStore.save(settings)
        if !result.succeeded, let error = result.errorMessage {
            noticeMessage = error
            noticeSeverity = .warning
        }
    }
}
