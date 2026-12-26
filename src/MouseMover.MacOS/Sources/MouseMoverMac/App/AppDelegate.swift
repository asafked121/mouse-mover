import AppKit
import Darwin
import MouseMoverMacCore
import SwiftUI

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    private var statusItem: NSStatusItem?
    private var mainWindow: NSWindow?
    private var viewModel: MainViewModel?
    private var isQuitting = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        if let oldPid = UpdateReleaseParser.parseWaitForPidArgument(CommandLine.arguments) {
            waitForProcessExit(pid: oldPid, timeoutSeconds: 3.0)
        }

        if ensureSingleInstance() == false {
            NSApp.terminate(nil)
            return
        }

        let currentVersion = loadAppVersion()
        let logger = RollingFileLogger()
        let settingsStore = AtomicFileSettingsStore(fileURL: MacAppDataPaths.settingsFileURL)
        let initialLoad = settingsStore.load()
        let inputSimulator = MacInputSimulator()
        let idleTime = MacIdleTimeProvider()
        let powerAssertion = MacPowerAssertion()
        let sessionMonitor = MacSessionStateMonitor()
        let clock = SystemClock()
        let random = SystemRandomProvider()
        let startupManager = MacStartupManager()
        let updateService = GitHubUpdateService(currentVersion: currentVersion)
        let tutorial = TutorialController()

        let stateMachine = MouseMoverStateMachine(
            inputSimulator: inputSimulator,
            idleTime: idleTime,
            powerAssertion: powerAssertion,
            clock: clock,
            random: random,
            sessionMonitor: sessionMonitor,
            initialSettings: initialLoad.settings
        )

        let vm = MainViewModel(
            stateMachine: stateMachine,
            tutorial: tutorial,
            settingsStore: settingsStore,
            startupManager: startupManager,
            inputSimulator: inputSimulator,
            updateService: updateService,
            requestQuitForUpdate: { [weak self] in
                self?.quitForUpdate()
            },
            logger: logger,
            currentVersion: currentVersion,
            initialLoad: initialLoad
        )
        vm.onLifecycleStateChanged = { [weak self] _ in
            self?.updateStatusItemUI()
        }
        self.viewModel = vm

        logger.info("Mouse Mover macOS v\(currentVersion) started.")
        setupStatusItem()
        setupMainWindow(viewModel: vm)
        updateStatusItemUI()

        // Quiet startup update check (scoped to GitHub Releases only).
        Task {
            try? await Task.sleep(nanoseconds: 2_000_000_000)
            await vm.checkForUpdates(silentIfUpToDateOrFailed: true)
        }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showMainWindow()
        return true
    }

    func applicationWillTerminate(_ notification: Notification) {
        viewModel?.shutdown()
    }

    func windowShouldClose(_ sender: NSWindow) -> Bool {
        if isQuitting {
            return true
        }

        sender.orderOut(nil)
        if let vm = viewModel, !vm.settings.hasSeenCloseToMenuBarTip {
            vm.markCloseToMenuBarTipSeen()
            showCloseToMenuBarTip()
        }
        return false
    }

    private func waitForProcessExit(pid: Int32, timeoutSeconds: TimeInterval) {
        let deadline = Date().addingTimeInterval(timeoutSeconds)
        while Date() < deadline {
            if kill(pid, 0) != 0 {
                return
            }
            Thread.sleep(forTimeInterval: 0.05)
        }
    }

    private func quitForUpdate() {
        isQuitting = true
        NSApp.terminate(nil)
    }

    private func ensureSingleInstance() -> Bool {
        guard let bundleID = Bundle.main.bundleIdentifier else {
            return true
        }
        let running = NSRunningApplication.runningApplications(withBundleIdentifier: bundleID)
        let others = running.filter { $0.processIdentifier != ProcessInfo.processInfo.processIdentifier }
        if let existing = others.first {
            existing.activate(options: [.activateIgnoringOtherApps])
            return false
        }
        return true
    }

    private func loadAppVersion() -> SemanticVersion {
        if let raw = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String,
           let parsed = UpdateReleaseParser.parseTagVersion(raw) {
            return parsed
        }
        return SemanticVersion(major: 1, minor: 0, patch: 0)
    }

    private func setupMainWindow(viewModel: MainViewModel) {
        let rootView = MainContentView(viewModel: viewModel)
        let hostingController = NSHostingController(rootView: rootView)

        let window = NSWindow(contentViewController: hostingController)
        window.title = "Mouse Mover"
        window.styleMask = [.titled, .closable, .miniaturizable]
        window.isReleasedWhenClosed = false
        window.center()
        window.delegate = self
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        self.mainWindow = window
    }

    private func setupStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item.button?.target = self
        item.button?.action = #selector(statusItemClicked)
        item.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
        self.statusItem = item
    }

    @objc private func statusItemClicked() {
        guard let event = NSApp.currentEvent else {
            showMainWindow()
            return
        }
        if event.type == .rightMouseUp {
            presentStatusMenu()
        } else {
            presentStatusMenu()
        }
    }

    private func presentStatusMenu() {
        guard let vm = viewModel, let statusItem else { return }

        let menu = NSMenu()
        let statusLine = NSMenuItem(title: vm.menuBarTooltip, action: nil, keyEquivalent: "")
        statusLine.isEnabled = false
        menu.addItem(statusLine)

        menu.addItem(.separator())

        let toggleItem = NSMenuItem(
            title: vm.menuBarToggleTitle,
            action: #selector(menuToggleClicked),
            keyEquivalent: ""
        )
        toggleItem.target = self
        menu.addItem(toggleItem)

        let openItem = NSMenuItem(
            title: "Open Mouse Mover",
            action: #selector(showMainWindow),
            keyEquivalent: ""
        )
        openItem.target = self
        menu.addItem(openItem)

        let tutorialItem = NSMenuItem(
            title: "Tutorial",
            action: #selector(menuTutorialClicked),
            keyEquivalent: ""
        )
        tutorialItem.target = self
        menu.addItem(tutorialItem)

        let updateItem = NSMenuItem(
            title: "Check for updates",
            action: #selector(menuCheckUpdatesClicked),
            keyEquivalent: ""
        )
        updateItem.target = self
        menu.addItem(updateItem)

        menu.addItem(.separator())

        let quitItem = NSMenuItem(
            title: "Quit",
            action: #selector(menuQuitClicked),
            keyEquivalent: "q"
        )
        quitItem.target = self
        menu.addItem(quitItem)

        statusItem.menu = menu
        statusItem.button?.performClick(nil)
        statusItem.menu = nil
    }

    private func updateStatusItemUI() {
        guard let vm = viewModel, let button = statusItem?.button else { return }

        let symbolName: String
        switch vm.currentState {
        case .active:
            symbolName = "computermouse.fill"
        case .yieldingToUser:
            symbolName = "hand.raised.fill"
        case .paused:
            symbolName = "pause.circle"
        case .tutorial:
            symbolName = "sparkles"
        case .idle:
            symbolName = "computermouse"
        }

        let image = NSImage(systemSymbolName: symbolName, accessibilityDescription: vm.menuBarTooltip)
        image?.isTemplate = true
        button.image = image
        button.toolTip = vm.menuBarTooltip
    }

    @objc private func showMainWindow() {
        mainWindow?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        viewModel?.refreshAccessibilityPermission()
    }

    @objc private func menuToggleClicked() {
        viewModel?.togglePauseResumeOrStart()
        updateStatusItemUI()
    }

    @objc private func menuTutorialClicked() {
        showMainWindow()
        viewModel?.startTutorial()
    }

    @objc private func menuCheckUpdatesClicked() {
        showMainWindow()
        Task { await viewModel?.checkForUpdates(silentIfUpToDateOrFailed: false) }
    }

    @objc private func menuQuitClicked() {
        isQuitting = true
        NSApp.terminate(nil)
    }

    private func showCloseToMenuBarTip() {
        let alert = NSAlert()
        alert.messageText = "Mouse Mover is still tucked in your menu bar"
        alert.informativeText =
            "Click the mouse icon in the top-right menu bar near the clock to open it again, pause, or choose Quit."
        alert.alertStyle = .informational
        alert.addButton(withTitle: "Got it")
        alert.runModal()
    }
}
