import MouseMoverMacCore
import SwiftUI

struct MainContentView: View {
    @ObservedObject var viewModel: MainViewModel

    var body: some View {
        VStack(spacing: 16) {
            headerRow

            if !viewModel.hasAccessibilityPermission {
                accessibilityBanner
            }

            if viewModel.showFirstLaunchBanner {
                firstLaunchBanner
            }

            if let updateMessage = viewModel.updatePromptMessage, viewModel.availableUpdate != nil {
                updateBanner(message: updateMessage)
            }

            if let notice = viewModel.noticeMessage {
                noticeBanner(message: notice, severity: viewModel.noticeSeverity)
            }

            statusSection
            primaryActionButton
            settingsCard
            footerRow
        }
        .padding(20)
        .frame(width: 440)
        .background(Color(nsColor: .windowBackgroundColor))
        .overlayPreferenceValue(SpotlightFrameKey.self) { anchors in
            if viewModel.isTutorialActive {
                TutorialSpotlightOverlay(viewModel: viewModel, anchors: anchors)
            }
        }
        .onAppear {
            viewModel.refreshAccessibilityPermission()
        }
    }

    private var headerRow: some View {
        HStack(alignment: .center, spacing: 10) {
            Image(systemName: "computermouse.fill")
                .font(.title2)
                .foregroundStyle(Color.accentColor)
                .accessibilityHidden(true)

            VStack(alignment: .leading, spacing: 1) {
                Text("Mouse Mover")
                    .font(.title3.weight(.semibold))
                Text("Keep your Mac awake effortlessly")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }

            Spacer()

            Button {
                viewModel.startTutorial()
            } label: {
                Label("Tutorial", systemImage: "questionmark.circle")
            }
            .buttonStyle(.bordered)
            .controlSize(.small)
            .accessibilityLabel("Open interactive tutorial")
            .accessibilityHint("Walks you through Mouse Mover step by step without changing your settings")
        }
    }

    private var accessibilityBanner: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label("One-time Accessibility permission needed", systemImage: "lock.shield.fill")
                .font(.callout.weight(.semibold))
            Text("Allow Mouse Mover in System Settings → Privacy & Security → Accessibility so it can nudge your cursor.")
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)

            HStack(spacing: 8) {
                Button("Open Settings") {
                    viewModel.requestAccessibilityPermission()
                }
                .buttonStyle(.borderedProminent)
                .controlSize(.small)

                Button("Check again") {
                    viewModel.refreshAccessibilityPermission()
                }
                .buttonStyle(.bordered)
                .controlSize(.small)
            }
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Color.orange.opacity(0.12), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 10, style: .continuous)
                .stroke(Color.orange.opacity(0.35), lineWidth: 1)
        )
    }

    private var firstLaunchBanner: some View {
        HStack(spacing: 10) {
            Image(systemName: "sparkles")
                .foregroundStyle(Color.accentColor)
            VStack(alignment: .leading, spacing: 2) {
                Text("New here?")
                    .font(.callout.weight(.semibold))
                Text("Take a 1-minute interactive tour.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            Spacer()
            Button("Take tour") {
                viewModel.startTutorial()
            }
            .buttonStyle(.borderedProminent)
            .controlSize(.small)

            Button("Dismiss") {
                viewModel.dismissFirstLaunchTutorial()
            }
            .buttonStyle(.plain)
            .font(.caption)
            .foregroundStyle(.secondary)
        }
        .padding(12)
        .background(Color.accentColor.opacity(0.1), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    }

    private func updateBanner(message: String) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Label("Update available", systemImage: "arrow.down.circle.fill")
                .font(.callout.weight(.semibold))
            Text(message)
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)

            HStack(spacing: 8) {
                Button(viewModel.isDownloadingUpdate ? "Downloading..." : "Download & Open") {
                    Task { await viewModel.installAvailableUpdate() }
                }
                .buttonStyle(.borderedProminent)
                .controlSize(.small)
                .disabled(viewModel.isDownloadingUpdate)

                Button("Later") {
                    viewModel.dismissAvailableUpdate()
                }
                .buttonStyle(.bordered)
                .controlSize(.small)
                .disabled(viewModel.isDownloadingUpdate)
            }
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Color.blue.opacity(0.12), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    }

    private func noticeBanner(message: String, severity: NoticeSeverity) -> some View {
        HStack(spacing: 8) {
            Image(systemName: severity == .warning ? "exclamationmark.triangle.fill" : "info.circle.fill")
                .foregroundStyle(severity == .warning ? .orange : .accentColor)
            Text(message)
                .font(.caption)
                .fixedSize(horizontal: false, vertical: true)
            Spacer()
            Button {
                viewModel.dismissNotice()
            } label: {
                Image(systemName: "xmark")
                    .font(.caption2.weight(.semibold))
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Dismiss message")
        }
        .padding(10)
        .background(
            (severity == .warning ? Color.orange : Color.accentColor).opacity(0.1),
            in: RoundedRectangle(cornerRadius: 10, style: .continuous)
        )
    }

    private var statusSection: some View {
        VStack(spacing: 6) {
            HStack(spacing: 8) {
                Image(systemName: viewModel.statusSymbol)
                    .foregroundStyle(viewModel.statusColor)
                Text(viewModel.statusText)
                    .font(.callout.weight(.semibold))
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 6)
            .background(viewModel.statusColor.opacity(0.14), in: Capsule())
            .accessibilityElement(children: .combine)
            .accessibilityLabel("Status: \(viewModel.statusText)")
            .anchorPreference(key: SpotlightFrameKey.self, value: .bounds) {
                ["StatusPill": $0]
            }

            Text(viewModel.helperSubtitle)
                .font(.caption)
                .foregroundStyle(.secondary)
                .multilineTextAlignment(.center)
        }
        .padding(.top, 4)
    }

    private var primaryActionButton: some View {
        Button {
            viewModel.togglePrimaryAction()
        } label: {
            Label(viewModel.primaryButtonText, systemImage: viewModel.primaryButtonSymbol)
                .font(.headline)
                .frame(maxWidth: .infinity)
                .padding(.vertical, 10)
        }
        .buttonStyle(.borderedProminent)
        .tint(viewModel.isActiveOrYielding ? .red : .accentColor)
        .accessibilityLabel(viewModel.primaryButtonAccessibilityLabel)
        .anchorPreference(key: SpotlightFrameKey.self, value: .bounds) {
            ["PrimaryStartStopButton": $0]
        }
    }

    private var settingsCard: some View {
        VStack(spacing: 12) {
            HStack {
                Text("How often")
                    .font(.callout)
                Spacer()
                Picker("How often", selection: Binding(
                    get: { viewModel.settings.intervalPreset },
                    set: { viewModel.setIntervalPreset($0) }
                )) {
                    ForEach(IntervalPreset.allCases, id: \.self) { preset in
                        Text(preset.displayName).tag(preset)
                    }
                }
                .labelsHidden()
                .frame(width: 230)
                .accessibilityLabel("How often to nudge the cursor")
            }

            Divider()

            HStack {
                Text("Auto-stop timer")
                    .font(.callout)
                Spacer()
                Picker("Auto-stop timer", selection: Binding(
                    get: { viewModel.settings.autoStopPreset },
                    set: { viewModel.setAutoStopPreset($0) }
                )) {
                    ForEach(AutoStopPreset.allCases, id: \.self) { preset in
                        Text(preset.displayName).tag(preset)
                    }
                }
                .labelsHidden()
                .frame(width: 230)
                .accessibilityLabel("Optional auto-stop timer")
            }

            Divider()

            Toggle(isOn: Binding(
                get: { viewModel.settings.startAtLogin },
                set: { viewModel.setStartAtLogin($0) }
            )) {
                Text("Start when I log in")
                    .font(.callout)
            }
            .toggleStyle(.switch)
            .accessibilityLabel("Start Mouse Mover when I log in to macOS")
        }
        .padding(14)
        .background(Color(nsColor: .controlBackgroundColor), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .stroke(Color.primary.opacity(0.08), lineWidth: 1)
        )
        .anchorPreference(key: SpotlightFrameKey.self, value: .bounds) {
            ["TimingAndAutoStopPanel": $0]
        }
    }

    private var footerRow: some View {
        HStack {
            Text(viewModel.currentVersionText)
                .font(.caption2)
                .foregroundStyle(.tertiary)

            Spacer()

            Button(viewModel.checkUpdatesButtonTitle) {
                Task { await viewModel.checkForUpdates(silentIfUpToDateOrFailed: false) }
            }
            .buttonStyle(.plain)
            .font(.caption)
            .foregroundStyle(Color.accentColor)
            .disabled(viewModel.isCheckingForUpdates || viewModel.isDownloadingUpdate)
            .accessibilityLabel("Check GitHub Releases for updates")
        }
        .padding(.top, 2)
    }
}
