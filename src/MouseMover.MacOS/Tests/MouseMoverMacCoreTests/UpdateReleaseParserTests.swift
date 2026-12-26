import XCTest
@testable import MouseMoverMacCore

final class UpdateReleaseParserTests: XCTestCase {
    func testParseTagVersionAcceptsStableAndRejectsPrerelease() {
        XCTAssertEqual(UpdateReleaseParser.parseTagVersion("v1.2.3"), SemanticVersion(major: 1, minor: 2, patch: 3))
        XCTAssertEqual(UpdateReleaseParser.parseTagVersion("V2.4"), SemanticVersion(major: 2, minor: 4, patch: 0))
        XCTAssertNil(UpdateReleaseParser.parseTagVersion("v1.2.3-beta.1"))
        XCTAssertNil(UpdateReleaseParser.parseTagVersion("invalid"))
    }

    func testAllowedUpdateURLStrictHostAndScheme() {
        XCTAssertTrue(UpdateReleaseParser.isAllowedUpdateURL(URL(string: "https://api.github.com/repos/asafked121/mouse-mover/releases/latest")))
        XCTAssertTrue(UpdateReleaseParser.isAllowedUpdateURL(URL(string: "https://github.com/asafked121/mouse-mover/releases/download/v1.2.0/MouseMover-macOS.dmg")))
        XCTAssertTrue(UpdateReleaseParser.isAllowedUpdateURL(URL(string: "https://objects.githubusercontent.com/some/path")))
        XCTAssertTrue(UpdateReleaseParser.isAllowedUpdateURL(URL(string: "https://release-assets.githubusercontent.com/some/path")))

        XCTAssertFalse(UpdateReleaseParser.isAllowedUpdateURL(URL(string: "http://github.com/insecure")))
        XCTAssertFalse(UpdateReleaseParser.isAllowedUpdateURL(URL(string: "https://evil.example.com/MouseMover-macOS.dmg")))
    }

    func testParseGitHubReleaseJSONFindsMacOSDmgAndChecksums() {
        let json = """
        {
          "tag_name": "v1.2.0",
          "html_url": "https://github.com/asafked121/mouse-mover/releases/tag/v1.2.0",
          "assets": [
            {
              "name": "MouseMover-Setup.exe",
              "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.2.0/MouseMover-Setup.exe"
            },
            {
              "name": "MouseMover-macOS.dmg",
              "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.2.0/MouseMover-macOS.dmg"
            },
            {
              "name": "SHA256SUMS.txt",
              "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.2.0/SHA256SUMS.txt"
            }
          ]
        }
        """

        let result = UpdateReleaseParser.parseGitHubReleaseJSON(json, currentVersion: SemanticVersion(major: 1, minor: 0, patch: 0))
        XCTAssertEqual(result.status, .updateAvailable)
        XCTAssertEqual(result.availableRelease?.tagName, "v1.2.0")
        XCTAssertEqual(result.availableRelease?.version, SemanticVersion(major: 1, minor: 2, patch: 0))
        XCTAssertEqual(result.availableRelease?.installerURL.lastPathComponent, "MouseMover-macOS.dmg")
        XCTAssertEqual(result.availableRelease?.checksumsURL.lastPathComponent, "SHA256SUMS.txt")
    }

    func testParseGitHubReleaseJSONArrayIgnoresDraftsAndPrereleases() {
        let json = """
        [
          { "tag_name": "v2.0.0", "draft": true, "prerelease": false, "assets": [] },
          { "tag_name": "v1.3.0", "draft": false, "prerelease": true, "assets": [] },
          {
            "tag_name": "v1.2.0",
            "draft": false,
            "prerelease": false,
            "html_url": "https://github.com/asafked121/mouse-mover/releases/tag/v1.2.0",
            "assets": [
              {
                "name": "MouseMover-macOS.dmg",
                "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.2.0/MouseMover-macOS.dmg"
              },
              {
                "name": "SHA256SUMS.txt",
                "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.2.0/SHA256SUMS.txt"
              }
            ]
          }
        ]
        """

        let result = UpdateReleaseParser.parseGitHubReleaseJSON(json, currentVersion: SemanticVersion(major: 1, minor: 0, patch: 0))
        XCTAssertEqual(result.status, .updateAvailable)
        XCTAssertEqual(result.availableRelease?.tagName, "v1.2.0")
    }

    func testParseGitHubReleaseJSONReturnsUpToDateWhenSameOrOlder() {
        let json = """
        { "tag_name": "v1.0.0", "assets": [] }
        """
        let result = UpdateReleaseParser.parseGitHubReleaseJSON(json, currentVersion: SemanticVersion(major: 1, minor: 0, patch: 0))
        XCTAssertEqual(result.status, .upToDate)
    }

    func testExtractExpectedSHA256() {
        let hash = String(repeating: "a", count: 64)
        let checksums = """
        \(String(repeating: "b", count: 64))  MouseMover-Setup.exe
        \(hash)  MouseMover-macOS.dmg
        """
        XCTAssertEqual(UpdateReleaseParser.extractExpectedSHA256(from: checksums, targetFileName: "MouseMover-macOS.dmg"), hash)
        XCTAssertNil(UpdateReleaseParser.extractExpectedSHA256(from: checksums, targetFileName: "Missing.dmg"))
    }

    func testParseWaitForPidArgument() {
        XCTAssertEqual(UpdateReleaseParser.parseWaitForPidArgument(["MouseMover", "--wait-for-pid", "12345"]), 12345)
        XCTAssertNil(UpdateReleaseParser.parseWaitForPidArgument(["MouseMover"]))
        XCTAssertNil(UpdateReleaseParser.parseWaitForPidArgument(["MouseMover", "--wait-for-pid"]))
        XCTAssertNil(UpdateReleaseParser.parseWaitForPidArgument(["MouseMover", "--wait-for-pid", "0"]))
        XCTAssertNil(UpdateReleaseParser.parseWaitForPidArgument(["MouseMover", "--wait-for-pid", "-42"]))
        XCTAssertNil(UpdateReleaseParser.parseWaitForPidArgument(["MouseMover", "--wait-for-pid", "abc"]))
    }
}
