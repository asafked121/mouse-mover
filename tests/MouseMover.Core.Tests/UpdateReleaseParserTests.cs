using MouseMover.Core.Updates;
using Xunit;

namespace MouseMover.Core.Tests;

public sealed class UpdateReleaseParserTests
{
    [Theory]
    [InlineData("v1.0.1", "1.0.1")]
    [InlineData("V2.3.4", "2.3.4")]
    [InlineData("1.2", "1.2.0")]
    public void TryParseTagVersion_ValidStableTags_ParsesNormalizedVersion(string tag, string expected)
    {
        bool parsed = UpdateReleaseParser.TryParseTagVersion(tag, out Version version);

        Assert.True(parsed);
        Assert.Equal(Version.Parse(expected), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1.0.0-beta.1")]
    [InlineData("not-a-version")]
    public void TryParseTagVersion_InvalidOrPrereleaseTags_ReturnsFalse(string? tag)
    {
        Assert.False(UpdateReleaseParser.TryParseTagVersion(tag, out _));
    }

    [Theory]
    [InlineData("https://api.github.com/repos/asafked121/mouse-mover/releases/latest", true)]
    [InlineData("https://github.com/asafked121/mouse-mover/releases/download/v1.0.2/MouseMover-Setup.exe", true)]
    [InlineData("https://objects.githubusercontent.com/some/asset", true)]
    [InlineData("https://release-assets.githubusercontent.com/some/asset", true)]
    [InlineData("http://github.com/asafked121/mouse-mover/releases/latest", false)]
    [InlineData("https://evil.example.com/MouseMover-Setup.exe", false)]
    [InlineData("https://github.com.evil.example.com/MouseMover-Setup.exe", false)]
    public void IsAllowedUpdateUri_StrictlyAllowsHttpsGitHubHostsOnly(string rawUri, bool expected)
    {
        Uri uri = new(rawUri);
        Assert.Equal(expected, UpdateReleaseParser.IsAllowedUpdateUri(uri));
    }

    [Fact]
    public void ParseGitHubReleaseJson_NewerReleaseWithBothAssets_ReturnsUpdateAvailable()
    {
        const string json = """
            {
              "tag_name": "v1.0.2",
              "html_url": "https://github.com/asafked121/mouse-mover/releases/tag/v1.0.2",
              "assets": [
                {
                  "name": "MouseMover-Setup.exe",
                  "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.0.2/MouseMover-Setup.exe"
                },
                {
                  "name": "SHA256SUMS.txt",
                  "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.0.2/SHA256SUMS.txt"
                }
              ]
            }
            """;

        UpdateCheckResult result = UpdateReleaseParser.ParseGitHubReleaseJson(json, new Version(1, 0, 1));

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.AvailableRelease);
        Assert.Equal(new Version(1, 0, 2), result.AvailableRelease!.Version);
    }

    [Fact]
    public void ParseGitHubReleaseJson_SameVersion_ReturnsUpToDate()
    {
        const string json = """{ "tag_name": "v1.0.1", "assets": [] }""";

        UpdateCheckResult result = UpdateReleaseParser.ParseGitHubReleaseJson(json, new Version(1, 0, 1));

        Assert.Equal(UpdateCheckStatus.UpToDate, result.Status);
        Assert.Null(result.AvailableRelease);
        Assert.Contains("up to date", result.PlainEnglishMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParseGitHubReleaseJson_UntrustedAssetHost_FailsSafely()
    {
        const string json = """
            {
              "tag_name": "v2.0.0",
              "assets": [
                {
                  "name": "MouseMover-Setup.exe",
                  "browser_download_url": "https://attacker.example.com/MouseMover-Setup.exe"
                },
                {
                  "name": "SHA256SUMS.txt",
                  "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v2.0.0/SHA256SUMS.txt"
                }
              ]
            }
            """;

        UpdateCheckResult result = UpdateReleaseParser.ParseGitHubReleaseJson(json, new Version(1, 0, 1));

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
        Assert.Null(result.AvailableRelease);
    }

    [Fact]
    public void ParseGitHubReleaseJson_Array_IgnoresMacReleasesAndDrafts()
    {
        const string json = """
            [
              {
                "tag_name": "mac-v2.0.0",
                "draft": false,
                "prerelease": false,
                "assets": [
                  {
                    "name": "MouseMover-macOS.dmg",
                    "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/mac-v2.0.0/MouseMover-macOS.dmg"
                  }
                ]
              },
              {
                "tag_name": "v1.2.0",
                "draft": true,
                "prerelease": false,
                "assets": []
              },
              {
                "tag_name": "v1.1.1",
                "draft": false,
                "prerelease": false,
                "html_url": "https://github.com/asafked121/mouse-mover/releases/tag/v1.1.1",
                "assets": [
                  {
                    "name": "MouseMover-Setup.exe",
                    "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.1.1/MouseMover-Setup.exe"
                  },
                  {
                    "name": "SHA256SUMS.txt",
                    "browser_download_url": "https://github.com/asafked121/mouse-mover/releases/download/v1.1.1/SHA256SUMS.txt"
                  }
                ]
              }
            ]
            """;

        UpdateCheckResult result = UpdateReleaseParser.ParseGitHubReleaseJson(json, new Version(1, 0, 1));

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.AvailableRelease);
        Assert.Equal("v1.1.1", result.AvailableRelease!.TagName);
        Assert.Equal(new Version(1, 1, 1), result.AvailableRelease.Version);
    }

    [Fact]
    public void ParseGitHubReleaseJson_MalformedJson_ReturnsFailed()
    {
        UpdateCheckResult result = UpdateReleaseParser.ParseGitHubReleaseJson("{broken", new Version(1, 0, 1));
        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
    }

    [Fact]
    public void TryExtractExpectedSha256_ValidChecksumLine_ExtractsLowercaseHex()
    {
        const string text = """
            AC17B97765BF550A7F18A52821DD5D330F5D3A2740FFEAD5DAE7D4F537599CDB  MouseMover-Setup.exe
            914fc2829027ae1d9f46153518bed26a1ff7f23d20723f19cfee7bf0b8eb368d  MouseMover.exe
            """;

        bool found = UpdateReleaseParser.TryExtractExpectedSha256(text, "MouseMover-Setup.exe", out string hex);

        Assert.True(found);
        Assert.Equal("ac17b97765bf550a7f18a52821dd5d330f5d3a2740ffead5dae7d4f537599cdb", hex);
    }

    [Fact]
    public void TryExtractExpectedSha256_MissingOrInvalidHash_ReturnsFalse()
    {
        Assert.False(UpdateReleaseParser.TryExtractExpectedSha256("abcd  MouseMover-Setup.exe", "MouseMover-Setup.exe", out _));
        Assert.False(UpdateReleaseParser.TryExtractExpectedSha256("914fc2829027ae1d9f46153518bed26a1ff7f23d20723f19cfee7bf0b8eb368d  Other.exe", "MouseMover-Setup.exe", out _));
    }
}
