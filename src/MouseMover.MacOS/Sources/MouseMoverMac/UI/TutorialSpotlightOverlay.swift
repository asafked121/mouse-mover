import MouseMoverMacCore
import SwiftUI

struct SpotlightFrameKey: PreferenceKey {
    static var defaultValue: [String: Anchor<CGRect>] = [:]

    static func reduce(value: inout [String: Anchor<CGRect>], nextValue: () -> [String: Anchor<CGRect>]) {
        value.merge(nextValue(), uniquingKeysWith: { _, new in new })
    }
}

struct TutorialSpotlightOverlay: View {
    @ObservedObject var viewModel: MainViewModel
    let anchors: [String: Anchor<CGRect>]

    var body: some View {
        let step = viewModel.currentTutorialStep

        GeometryReader { proxy in
            let spotlightRect = anchors[step.targetId].map { proxy[$0].insetBy(dx: -8, dy: -8) }

            ZStack {
                // Dimmed backdrop with a cutout around the real control when present.
                SpotlightBackdropShape(cutout: spotlightRect)
                    .fill(Color.black.opacity(0.58), style: FillStyle(eoFill: true))
                    .ignoresSafeArea()

                if let rect = spotlightRect {
                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                        .stroke(Color.accentColor, lineWidth: 2.5)
                        .frame(width: rect.width, height: rect.height)
                        .position(x: rect.midX, y: rect.midY)
                        .shadow(color: Color.accentColor.opacity(0.45), radius: 8)
                }

                VStack(spacing: 0) {
                    if shouldPlaceCardBelow(spotlightRect, containerHeight: proxy.size.height) {
                        Spacer(minLength: (spotlightRect?.maxY ?? 120) + 14)
                    } else {
                        Spacer()
                    }

                    calloutCard(for: step)
                        .padding(.horizontal, 20)

                    if shouldPlaceCardBelow(spotlightRect, containerHeight: proxy.size.height) {
                        Spacer()
                    } else {
                        Spacer(minLength: 20)
                    }
                }
            }
            .animation(.easeInOut(duration: 0.2), value: step.stepNumber)
        }
        .accessibilityElement(children: .contain)
        .accessibilityLabel("Interactive tutorial, step \(step.stepNumber) of \(step.totalSteps)")
    }

    private func shouldPlaceCardBelow(_ rect: CGRect?, containerHeight: CGFloat) -> Bool {
        guard let rect else { return false }
        return rect.midY < containerHeight * 0.45
    }

    @ViewBuilder
    private func calloutCard(for step: TutorialStepDefinition) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("Step \(step.stepNumber) of \(step.totalSteps)")
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(Color.accentColor)
                Spacer()
                Button("Skip") {
                    viewModel.exitTutorial()
                }
                .buttonStyle(.plain)
                .font(.caption)
                .foregroundStyle(.secondary)
                .keyboardShortcut(.escape, modifiers: [])
                .accessibilityLabel("Skip tutorial")
            }

            Text(step.title)
                .font(.headline)

            Text(step.description)
                .font(.callout)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)

            if step.isInteractive {
                HStack(spacing: 10) {
                    Button {
                        viewModel.runTutorialPreview()
                    } label: {
                        Label("Try a gentle nudge", systemImage: "cursorarrow.motionlines")
                    }
                    .buttonStyle(.borderedProminent)
                    .controlSize(.small)
                    .accessibilityLabel("Try a gentle preview nudge")

                    if viewModel.interactiveStepCompleted {
                        Label("Nice! Did you see it?", systemImage: "checkmark.circle.fill")
                            .font(.caption.weight(.medium))
                            .foregroundStyle(.green)
                    }
                }
            } else if step.targetId == "MenuBarAndWindowIllustration" {
                menuBarIllustration
            } else if step.targetId == "KeepInDockIllustration" {
                keepInDockIllustration
            }

            HStack {
                if viewModel.canGoBackInTutorial {
                    Button("Back") {
                        viewModel.tutorialBack()
                    }
                    .buttonStyle(.bordered)
                }

                Spacer()

                Button(viewModel.isLastTutorialStep ? "Done" : "Next") {
                    viewModel.tutorialNext()
                }
                .buttonStyle(.borderedProminent)
                .keyboardShortcut(.defaultAction)
            }
            .padding(.top, 2)
        }
        .padding(16)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .stroke(Color.primary.opacity(0.12), lineWidth: 1)
        )
        .shadow(color: .black.opacity(0.25), radius: 18, y: 8)
    }

    private var menuBarIllustration: some View {
        HStack(spacing: 12) {
            Image(systemName: "computermouse.fill")
                .font(.title3)
                .foregroundStyle(Color.accentColor)
            VStack(alignment: .leading, spacing: 2) {
                Text("Top-right Menu Bar icon")
                    .font(.caption.weight(.semibold))
                Text("Click it anytime to Pause, Open, or Quit.")
                    .font(.caption2)
                    .foregroundStyle(.secondary)
            }
            Spacer()
        }
        .padding(10)
        .background(Color.accentColor.opacity(0.1), in: RoundedRectangle(cornerRadius: 10))
    }

    private var keepInDockIllustration: some View {
        HStack(spacing: 8) {
            Label("Right-click Dock icon", systemImage: "cursorarrow.click.2")
            Image(systemName: "chevron.right")
                .font(.caption2)
            Text("Options → Keep in Dock")
                .fontWeight(.semibold)
        }
        .font(.caption)
        .padding(10)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Color.accentColor.opacity(0.1), in: RoundedRectangle(cornerRadius: 10))
    }
}

private struct SpotlightBackdropShape: Shape {
    let cutout: CGRect?

    func path(in rect: CGRect) -> Path {
        var path = Path()
        path.addRect(rect)
        if let cutout {
            path.addRoundedRect(in: cutout, cornerSize: CGSize(width: 12, height: 12))
        }
        return path
    }
}
