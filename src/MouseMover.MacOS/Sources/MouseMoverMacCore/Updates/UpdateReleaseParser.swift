import Foundation

public struct SemanticVersion: Comparable, Equatable, CustomStringConvertible, Sendable {
    public let major: Int
    public let minor: Int
    public let patch: Int

    public init(major: Int, minor: Int, patch: Int = 0) {
        self.major = max(0, major)
        self.minor = max(0, minor)
        self.patch = max(0, patch)
    }

    public var description: String {
        "\(major).\(minor).\(patch)"
    }

    public static func < (lhs: SemanticVersion, rhs: SemanticVersion) -> Bool {
        if lhs.major != rhs.major { return lhs.major < rhs.major }
        if lhs.minor != rhs.minor { return lhs.minor < rhs.minor }
        return lhs.patch < rhs.patch
    }
}

public enum UpdateCheckStatus: Equatable, Sendable {
    case upToDate
    case updateAvailable
    case failed
}

public struct UpdateReleaseInfo: Equatable, Sendable {
    public let version: SemanticVersion
    public let tagName: String
    public let installerURL: URL
    public let checksumsURL: URL
    public let releasePageURL: URL

    public init(
        version: SemanticVersion,
        tagName: String,
        installerURL: URL,
        checksumsURL: URL,
        releasePageURL: URL
    ) {
        self.version = version
        self.tagName = tagName
        self.installerURL = installerURL
        self.checksumsURL = checksumsURL
        self.releasePageURL = releasePageURL
    }
}

public struct UpdateCheckResult: Equatable, Sendable {
    public let status: UpdateCheckStatus
    public let currentVersion: SemanticVersion
    public let availableRelease: UpdateReleaseInfo?
    public let plainEnglishMessage: String

    public init(
        status: UpdateCheckStatus,
        currentVersion: SemanticVersion,
        availableRelease: UpdateReleaseInfo?,
        plainEnglishMessage: String
    ) {
        self.status = status
        self.currentVersion = currentVersion
        self.availableRelease = availableRelease
        self.plainEnglishMessage = plainEnglishMessage
    }
}

public struct UpdateDownloadResult: Equatable, Sendable {
    public let succeeded: Bool
    public let verifiedFilePath: String?
    public let plainEnglishError: String?

    public init(succeeded: Bool, verifiedFilePath: String?, plainEnglishError: String?) {
        self.succeeded = succeeded
        self.verifiedFilePath = verifiedFilePath
        self.plainEnglishError = plainEnglishError
    }
}

public enum UpdateInstallOutcome: Equatable, Sendable {
    case relaunching
    case openedInstallerManually
    case failed
}

public struct UpdateInstallResult: Equatable, Sendable {
    public let outcome: UpdateInstallOutcome
    public let plainEnglishMessage: String?

    public init(outcome: UpdateInstallOutcome, plainEnglishMessage: String? = nil) {
        self.outcome = outcome
        self.plainEnglishMessage = plainEnglishMessage
    }
}

/// Pure, offline parser and allowlist validator for GitHub Releases update metadata
/// and SHA256SUMS.txt files.
public enum UpdateReleaseParser {
    public static let installerAssetName = "MouseMover-macOS.dmg"
    public static let checksumsAssetName = "SHA256SUMS.txt"

    public static let allowedHosts: Set<String> = [
        "api.github.com",
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    ]

    public static func parseTagVersion(_ tagName: String?) -> SemanticVersion? {
        guard var trimmed = tagName?.trimmingCharacters(in: .whitespacesAndNewlines),
              !trimmed.isEmpty else {
            return nil
        }

        if trimmed.hasPrefix("v") || trimmed.hasPrefix("V") {
            trimmed.removeFirst()
        }

        // Ignore prerelease/build metadata suffixes so comparisons stay strictly stable semver.
        if trimmed.contains("-") || trimmed.contains("+") {
            return nil
        }

        let parts = trimmed.split(separator: ".", omittingEmptySubsequences: false)
        guard parts.count == 2 || parts.count == 3 else {
            return nil
        }

        guard let major = Int(parts[0]), major >= 0,
              let minor = Int(parts[1]), minor >= 0 else {
            return nil
        }

        let patch: Int
        if parts.count == 3 {
            guard let parsedPatch = Int(parts[2]), parsedPatch >= 0 else {
                return nil
            }
            patch = parsedPatch
        } else {
            patch = 0
        }

        return SemanticVersion(major: major, minor: minor, patch: patch)
    }

    public static func isNewerVersion(current: SemanticVersion, candidate: SemanticVersion) -> Bool {
        candidate > current
    }

    public static func isAllowedUpdateURL(_ url: URL?) -> Bool {
        guard let url,
              url.scheme?.lowercased() == "https",
              let host = url.host?.lowercased() else {
            return false
        }
        return allowedHosts.contains(host)
    }

    public static func parseGitHubReleaseJSON(_ json: String?, currentVersion: SemanticVersion) -> UpdateCheckResult {
        guard let json,
              !json.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              let data = json.data(using: .utf8) else {
            return failedResult(currentVersion: currentVersion)
        }

        return parseGitHubReleaseJSON(data, currentVersion: currentVersion)
    }

    public static func parseGitHubReleaseJSON(_ data: Data, currentVersion: SemanticVersion) -> UpdateCheckResult {
        let jsonObject: Any
        do {
            jsonObject = try JSONSerialization.jsonObject(with: data, options: [])
        } catch {
            return failedResult(currentVersion: currentVersion)
        }

        if let releases = jsonObject as? [[String: Any]] {
            var bestRelease: (version: SemanticVersion, object: [String: Any])?
            for release in releases {
                if (release["draft"] as? Bool) == true || (release["prerelease"] as? Bool) == true {
                    continue
                }
                guard let tagName = release["tag_name"] as? String,
                      let version = parseTagVersion(tagName) else {
                    continue
                }
                if bestRelease == nil || version > bestRelease!.version {
                    bestRelease = (version, release)
                }
            }

            guard let selected = bestRelease else {
                return UpdateCheckResult(
                    status: .upToDate,
                    currentVersion: currentVersion,
                    availableRelease: nil,
                    plainEnglishMessage: "You're up to date (v\(currentVersion))."
                )
            }

            return evaluateSingleReleaseObject(selected.object, currentVersion: currentVersion)
        }

        guard let root = jsonObject as? [String: Any] else {
            return failedResult(currentVersion: currentVersion)
        }

        return evaluateSingleReleaseObject(root, currentVersion: currentVersion)
    }

    private static func evaluateSingleReleaseObject(_ root: [String: Any], currentVersion: SemanticVersion) -> UpdateCheckResult {
        guard let tagName = root["tag_name"] as? String,
              let latestVersion = parseTagVersion(tagName) else {
            return failedResult(currentVersion: currentVersion)
        }

        if !isNewerVersion(current: currentVersion, candidate: latestVersion) {
            return UpdateCheckResult(
                status: .upToDate,
                currentVersion: currentVersion,
                availableRelease: nil,
                plainEnglishMessage: "You're up to date (v\(currentVersion))."
            )
        }

        var releasePageURL: URL?
        if let rawPage = root["html_url"] as? String,
           let parsedPage = URL(string: rawPage),
           isAllowedUpdateURL(parsedPage) {
            releasePageURL = parsedPage
        }

        var installerURL: URL?
        var checksumsURL: URL?

        if let assets = root["assets"] as? [[String: Any]] {
            for asset in assets {
                guard let name = asset["name"] as? String,
                      let rawURL = asset["browser_download_url"] as? String,
                      let assetURL = URL(string: rawURL),
                      isAllowedUpdateURL(assetURL) else {
                    continue
                }

                if name.caseInsensitiveCompare(installerAssetName) == .orderedSame {
                    installerURL = assetURL
                } else if name.caseInsensitiveCompare(checksumsAssetName) == .orderedSame {
                    checksumsURL = assetURL
                }
            }
        }

        guard let installerURL, let checksumsURL else {
            return UpdateCheckResult(
                status: .failed,
                currentVersion: currentVersion,
                availableRelease: nil,
                plainEnglishMessage:
                    "A new version was found, but its macOS download files aren't ready yet. Please check back in a few minutes."
            )
        }

        let info = UpdateReleaseInfo(
            version: latestVersion,
            tagName: tagName.trimmingCharacters(in: .whitespacesAndNewlines),
            installerURL: installerURL,
            checksumsURL: checksumsURL,
            releasePageURL: releasePageURL ?? installerURL
        )

        return UpdateCheckResult(
            status: .updateAvailable,
            currentVersion: currentVersion,
            availableRelease: info,
            plainEnglishMessage:
                "Version v\(latestVersion) is available (you have v\(currentVersion)). Would you like to update?"
        )
    }

    public static func extractExpectedSHA256(from checksumsText: String?, targetFileName: String) -> String? {
        guard let checksumsText, !checksumsText.isEmpty, !targetFileName.isEmpty else {
            return nil
        }

        let lines = checksumsText.split(whereSeparator: \.isNewline)
        for rawLine in lines {
            let parts = rawLine.trimmingCharacters(in: .whitespaces)
                .split(whereSeparator: { $0 == " " || $0 == "\t" })
            guard parts.count >= 2 else { continue }

            let candidateHash = String(parts[0])
            var candidateName = String(parts[1])
            while candidateName.hasPrefix("*") {
                candidateName.removeFirst()
            }

            guard candidateName.caseInsensitiveCompare(targetFileName) == .orderedSame else {
                continue
            }

            if candidateHash.count == 64 && candidateHash.allSatisfy(\.isHexDigit) {
                return candidateHash.lowercased()
            }
        }

        return nil
    }

    public static func parseWaitForPidArgument(_ arguments: [String]) -> Int32? {
        guard let index = arguments.firstIndex(of: "--wait-for-pid"),
              index + 1 < arguments.count,
              let pid = Int32(arguments[index + 1]),
              pid > 0 else {
            return nil
        }
        return pid
    }

    private static func failedResult(currentVersion: SemanticVersion) -> UpdateCheckResult {
        UpdateCheckResult(
            status: .failed,
            currentVersion: currentVersion,
            availableRelease: nil,
            plainEnglishMessage: "Couldn't check for updates right now. Please try again later."
        )
    }
}
