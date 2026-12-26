import AppKit
import CryptoKit
import Foundation
import MouseMoverMacCore

/// Strictly scoped GitHub Releases update checker and SHA-256-verified downloader
/// (Decision 010 / Decision 011). Zero telemetry, analytics, or crash uploads.
final class GitHubUpdateService: NSObject, UpdateServiceProtocol {
    static let latestReleaseAPIURL = URL(string: "https://api.github.com/repos/asafked121/mouse-mover/releases/latest")!

    private static let maxChecksumsBytes = 64 * 1024
    private static let maxInstallerBytes = 150 * 1024 * 1024
    private static let maxReleaseJSONBytes = 1024 * 1024

    private let updatesDirectory: URL
    private let currentVersion: SemanticVersion
    private lazy var session: URLSession = {
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 15
        config.timeoutIntervalForResource = 120
        config.httpAdditionalHeaders = [
            "User-Agent": "MouseMover-macOS/\(currentVersion)",
            "Accept": "application/vnd.github+json",
        ]
        return URLSession(configuration: config, delegate: self, delegateQueue: nil)
    }()

    init(currentVersion: SemanticVersion, updatesDirectory: URL = MacAppDataPaths.updatesDirectory) {
        self.currentVersion = currentVersion
        self.updatesDirectory = updatesDirectory
        super.init()
    }

    func checkForUpdates(currentVersion: SemanticVersion) async -> UpdateCheckResult {
        do {
            let (data, response) = try await fetchData(from: Self.latestReleaseAPIURL, maxBytes: Self.maxReleaseJSONBytes)
            guard (200...299).contains(response.statusCode) else {
                return UpdateCheckResult(
                    status: .failed,
                    currentVersion: currentVersion,
                    availableRelease: nil,
                    plainEnglishMessage: "Couldn't check for updates right now. Please try again later."
                )
            }
            return UpdateReleaseParser.parseGitHubReleaseJSON(data, currentVersion: currentVersion)
        } catch {
            return UpdateCheckResult(
                status: .failed,
                currentVersion: currentVersion,
                availableRelease: nil,
                plainEnglishMessage: "Couldn't check for updates right now. Check your internet connection and try again."
            )
        }
    }

    func downloadAndVerifyInstaller(release: UpdateReleaseInfo) async -> UpdateDownloadResult {
        guard UpdateReleaseParser.isAllowedUpdateURL(release.installerURL),
              UpdateReleaseParser.isAllowedUpdateURL(release.checksumsURL) else {
            return UpdateDownloadResult(
                succeeded: false,
                verifiedFilePath: nil,
                plainEnglishError: "The update download link wasn't recognized as safe, so we stopped."
            )
        }

        let fm = FileManager.default
        let safeVersion = release.version.description
        let finalURL = updatesDirectory.appendingPathComponent("MouseMover-macOS-\(safeVersion).dmg")
        let tempURL = updatesDirectory.appendingPathComponent("MouseMover-macOS-\(safeVersion).\(UUID().uuidString).dmg.tmp")

        do {
            try fm.createDirectory(at: updatesDirectory, withIntermediateDirectories: true)

            // 1. Download SHA256SUMS.txt and extract expected hash.
            let (checksumsData, checksumsResponse) = try await fetchData(
                from: release.checksumsURL,
                maxBytes: Self.maxChecksumsBytes
            )
            guard (200...299).contains(checksumsResponse.statusCode),
                  let checksumsText = String(data: checksumsData, encoding: .utf8),
                  let expectedHex = UpdateReleaseParser.extractExpectedSHA256(
                      from: checksumsText,
                      targetFileName: UpdateReleaseParser.installerAssetName
                  ),
                  let expectedBytes = Data(hexString: expectedHex) else {
                return UpdateDownloadResult(
                    succeeded: false,
                    verifiedFilePath: nil,
                    plainEnglishError: "Couldn't verify the update file list. Please download it manually from GitHub Releases."
                )
            }

            // 2. Download DMG to a temp sibling file and compute SHA-256.
            let (dmgData, dmgResponse) = try await fetchData(
                from: release.installerURL,
                maxBytes: Self.maxInstallerBytes
            )
            guard (200...299).contains(dmgResponse.statusCode) else {
                return UpdateDownloadResult(
                    succeeded: false,
                    verifiedFilePath: nil,
                    plainEnglishError: "Couldn't download the update right now. Please try again."
                )
            }

            let actualDigest = Data(SHA256.hash(data: dmgData))
            guard constantTimeEquals(actualDigest, expectedBytes) else {
                return UpdateDownloadResult(
                    succeeded: false,
                    verifiedFilePath: nil,
                    plainEnglishError: "The downloaded update didn't pass the safety check, so it was removed."
                )
            }

            try dmgData.write(to: tempURL, options: [.withoutOverwriting])
            if fm.fileExists(atPath: finalURL.path) {
                _ = try fm.replaceItemAt(finalURL, withItemAt: tempURL)
            } else {
                try fm.moveItem(at: tempURL, to: finalURL)
            }

            return UpdateDownloadResult(succeeded: true, verifiedFilePath: finalURL.path, plainEnglishError: nil)
        } catch {
            try? fm.removeItem(at: tempURL)
            return UpdateDownloadResult(
                succeeded: false,
                verifiedFilePath: nil,
                plainEnglishError: "Couldn't download the update right now. Please check your connection and try again."
            )
        }
    }

    func installVerifiedUpdate(at path: String) async -> UpdateInstallResult {
        let fm = FileManager.default
        let candidateURL = URL(fileURLWithPath: path).standardizedFileURL
        let allowedDir = updatesDirectory.standardizedFileURL.path + "/"
        guard candidateURL.path.hasPrefix(allowedDir),
              fm.fileExists(atPath: candidateURL.path) else {
            return UpdateInstallResult(
                outcome: .failed,
                plainEnglishMessage: "The verified update file couldn't be found. Please try again."
            )
        }

        let currentAppURL = Bundle.main.bundleURL.standardizedFileURL
        let parentDir = currentAppURL.deletingLastPathComponent()
        let canReplaceInPlace =
            currentAppURL.pathExtension == "app"
            && !currentAppURL.path.hasPrefix("/Volumes/")
            && fm.isWritableFile(atPath: parentDir.path)

        guard canReplaceInPlace else {
            return openFallbackInstaller(candidateURL)
        }

        do {
            try await Task.detached(priority: .userInitiated) {
                try Self.replaceAppBundleFromVerifiedDMG(
                    dmgURL: candidateURL,
                    currentAppURL: currentAppURL,
                    parentDir: parentDir
                )
            }.value

            let config = NSWorkspace.OpenConfiguration()
            config.createsNewApplicationInstance = true
            config.arguments = ["--wait-for-pid", "\(ProcessInfo.processInfo.processIdentifier)"]
            _ = try await NSWorkspace.shared.openApplication(at: currentAppURL, configuration: config)

            return UpdateInstallResult(
                outcome: .relaunching,
                plainEnglishMessage: "Update installed! Restarting Mouse Mover..."
            )
        } catch {
            return openFallbackInstaller(candidateURL)
        }
    }

    private func openFallbackInstaller(_ dmgURL: URL) -> UpdateInstallResult {
        if NSWorkspace.shared.open(dmgURL) {
            return UpdateInstallResult(
                outcome: .openedInstallerManually,
                plainEnglishMessage:
                    "Mouse Mover couldn't replace itself in its current folder, so we opened the update—drag Mouse Mover into Applications to finish."
            )
        }
        return UpdateInstallResult(
            outcome: .failed,
            plainEnglishMessage: "Couldn't install the update automatically. Please try downloading it from GitHub Releases."
        )
    }

    private static func replaceAppBundleFromVerifiedDMG(
        dmgURL: URL,
        currentAppURL: URL,
        parentDir: URL
    ) throws {
        let fm = FileManager.default
        let mountPoint = fm.temporaryDirectory.appendingPathComponent("MouseMover-Mount-\(UUID().uuidString)", isDirectory: true)
        let stagedAppURL = parentDir.appendingPathComponent(".MouseMover-update-\(UUID().uuidString).app", isDirectory: true)
        var mounted = false
        var swapped = false

        try fm.createDirectory(at: mountPoint, withIntermediateDirectories: true)
        defer {
            if mounted {
                _ = try? runHdiutil(arguments: ["detach", mountPoint.path, "-quiet"])
            }
            try? fm.removeItem(at: mountPoint)
            if !swapped {
                try? fm.removeItem(at: stagedAppURL)
            }
        }

        try runHdiutil(arguments: ["attach", dmgURL.path, "-mountpoint", mountPoint.path, "-nobrowse", "-readonly", "-quiet"])
        mounted = true

        let mountedAppURL = mountPoint.appendingPathComponent("MouseMover.app", isDirectory: true)
        let mountedExecutable = mountedAppURL.appendingPathComponent("Contents/MacOS/MouseMover")
        guard fm.fileExists(atPath: mountedAppURL.path),
              fm.isExecutableFile(atPath: mountedExecutable.path) else {
            throw CocoaError(.fileNoSuchFile)
        }

        try fm.copyItem(at: mountedAppURL, to: stagedAppURL)

        try runHdiutil(arguments: ["detach", mountPoint.path, "-quiet"])
        mounted = false

        _ = try fm.replaceItemAt(currentAppURL, withItemAt: stagedAppURL)
        swapped = true
    }

    @discardableResult
    private static func runHdiutil(arguments: [String]) throws -> Int32 {
        let tool = Process()
        tool.executableURL = URL(fileURLWithPath: "/usr/bin/hdiutil")
        tool.arguments = arguments
        tool.standardOutput = Pipe()
        tool.standardError = Pipe()
        try tool.run()
        tool.waitUntilExit()
        guard tool.terminationStatus == 0 else {
            throw CocoaError(.fileReadUnknown)
        }
        return tool.terminationStatus
    }

    private func fetchData(from url: URL, maxBytes: Int) async throws -> (Data, HTTPURLResponse) {
        guard UpdateReleaseParser.isAllowedUpdateURL(url) else {
            throw URLError(.unsupportedURL)
        }

        var request = URLRequest(url: url)
        request.httpMethod = "GET"
        let (data, response) = try await session.data(for: request)
        guard let httpResponse = response as? HTTPURLResponse else {
            throw URLError(.badServerResponse)
        }
        guard data.count <= maxBytes else {
            throw URLError(.dataLengthExceedsMaximum)
        }
        return (data, httpResponse)
    }

    private func constantTimeEquals(_ lhs: Data, _ rhs: Data) -> Bool {
        guard lhs.count == rhs.count else { return false }
        var diff: UInt8 = 0
        for (a, b) in zip(lhs, rhs) {
            diff |= (a ^ b)
        }
        return diff == 0
    }
}

extension GitHubUpdateService: URLSessionTaskDelegate {
    func urlSession(
        _ session: URLSession,
        task: URLSessionTask,
        willPerformHTTPRedirection response: HTTPURLResponse,
        newRequest request: URLRequest,
        completionHandler: @escaping (URLRequest?) -> Void
    ) {
        guard let targetURL = request.url, UpdateReleaseParser.isAllowedUpdateURL(targetURL) else {
            completionHandler(nil)
            return
        }
        completionHandler(request)
    }
}

private extension Data {
    init?(hexString: String) {
        guard hexString.count % 2 == 0 else { return nil }
        var bytes = [UInt8]()
        bytes.reserveCapacity(hexString.count / 2)
        var index = hexString.startIndex
        while index < hexString.endIndex {
            let nextIndex = hexString.index(index, offsetBy: 2)
            guard let byte = UInt8(hexString[index..<nextIndex], radix: 16) else {
                return nil
            }
            bytes.append(byte)
            index = nextIndex
        }
        self.init(bytes)
    }
}
