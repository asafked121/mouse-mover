using System.Text.Json;

namespace MouseMover.Core.Updates;

/// <summary>
/// Pure, offline parser and allowlist validator for GitHub Releases update metadata
/// and SHA256SUMS.txt files.
/// </summary>
public static class UpdateReleaseParser
{
    public const string InstallerAssetName = "MouseMover-Setup.exe";
    public const string ChecksumsAssetName = "SHA256SUMS.txt";

    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "api.github.com",
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };

    public static bool TryParseTagVersion(string? tagName, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tagName))
        {
            return false;
        }

        string trimmed = tagName.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        // Ignore prerelease/build metadata suffixes so comparisons stay strictly stable numeric semver.
        int suffixIdx = trimmed.IndexOfAny(['-', '+']);
        if (suffixIdx >= 0)
        {
            return false;
        }

        if (!Version.TryParse(trimmed, out Version? parsed) || parsed is null)
        {
            return false;
        }

        if (parsed.Major < 0 || parsed.Minor < 0)
        {
            return false;
        }

        int build = parsed.Build >= 0 ? parsed.Build : 0;
        version = new Version(parsed.Major, parsed.Minor, build);
        return true;
    }

    public static Version NormalizeVersion(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new Version(
            Math.Max(0, version.Major),
            Math.Max(0, version.Minor),
            Math.Max(0, version.Build));
    }

    public static bool IsNewerVersion(Version current, Version candidate)
        => NormalizeVersion(candidate) > NormalizeVersion(current);

    public static bool IsAllowedUpdateUri(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return AllowedHosts.Contains(uri.Host);
    }

    public static UpdateCheckResult ParseGitHubReleaseJson(string? json, Version currentVersion)
    {
        Version normalizedCurrent = NormalizeVersion(currentVersion);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                normalizedCurrent,
                null,
                "Couldn't check for updates right now. Please try again later.");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
            {
                Version? bestVersion = null;
                JsonElement? bestElement = null;

                foreach (JsonElement item in root.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (item.TryGetProperty("draft", out JsonElement draftEl) && draftEl.ValueKind == JsonValueKind.True)
                    {
                        continue;
                    }

                    if (item.TryGetProperty("prerelease", out JsonElement preEl) && preEl.ValueKind == JsonValueKind.True)
                    {
                        continue;
                    }

                    if (!item.TryGetProperty("tag_name", out JsonElement itemTagEl)
                        || itemTagEl.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    string? itemTag = itemTagEl.GetString()?.Trim();
                    if (string.IsNullOrWhiteSpace(itemTag)
                        || itemTag.StartsWith("mac-", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!TryParseTagVersion(itemTag, out Version candidateVersion))
                    {
                        continue;
                    }

                    if (bestVersion is null || candidateVersion > bestVersion)
                    {
                        bestVersion = candidateVersion;
                        bestElement = item;
                    }
                }

                if (bestElement is null)
                {
                    return new UpdateCheckResult(
                        UpdateCheckStatus.UpToDate,
                        normalizedCurrent,
                        null,
                        $"You're up to date (v{normalizedCurrent.ToString(3)}).");
                }

                return EvaluateSingleReleaseObject(bestElement.Value, normalizedCurrent);
            }

            if (root.ValueKind != JsonValueKind.Object)
            {
                return FailedResult(normalizedCurrent);
            }

            return EvaluateSingleReleaseObject(root, normalizedCurrent);
        }
        catch (JsonException)
        {
            return FailedResult(normalizedCurrent);
        }
    }

    private static UpdateCheckResult EvaluateSingleReleaseObject(JsonElement root, Version normalizedCurrent)
    {
        if (!root.TryGetProperty("tag_name", out JsonElement tagElement)
            || tagElement.ValueKind != JsonValueKind.String
            || !TryParseTagVersion(tagElement.GetString(), out Version latestVersion))
        {
            return FailedResult(normalizedCurrent);
        }

        string tagName = tagElement.GetString()!.Trim();
        if (!IsNewerVersion(normalizedCurrent, latestVersion))
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.UpToDate,
                normalizedCurrent,
                null,
                $"You're up to date (v{normalizedCurrent.ToString(3)}).");
        }

        Uri? releasePageUri = null;
        if (root.TryGetProperty("html_url", out JsonElement htmlUrlElement)
            && htmlUrlElement.ValueKind == JsonValueKind.String
            && Uri.TryCreate(htmlUrlElement.GetString(), UriKind.Absolute, out Uri? parsedPage)
            && IsAllowedUpdateUri(parsedPage))
        {
            releasePageUri = parsedPage;
        }

        Uri? installerUri = null;
        Uri? checksumsUri = null;

        if (root.TryGetProperty("assets", out JsonElement assetsElement)
            && assetsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assetsElement.EnumerateArray())
            {
                if (!asset.TryGetProperty("name", out JsonElement nameEl)
                    || nameEl.ValueKind != JsonValueKind.String
                    || !asset.TryGetProperty("browser_download_url", out JsonElement urlEl)
                    || urlEl.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string? name = nameEl.GetString();
                string? rawUrl = urlEl.GetString();
                if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? assetUri) || !IsAllowedUpdateUri(assetUri))
                {
                    continue;
                }

                if (string.Equals(name, InstallerAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    installerUri = assetUri;
                }
                else if (string.Equals(name, ChecksumsAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    checksumsUri = assetUri;
                }
            }
        }

        if (installerUri is null || checksumsUri is null)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                normalizedCurrent,
                null,
                "A new version was found, but its installer files aren't ready yet. Please check back in a few minutes.");
        }

        UpdateReleaseInfo info = new(
            Version: latestVersion,
            TagName: tagName,
            InstallerUrl: installerUri,
            ChecksumsUrl: checksumsUri,
            ReleasePageUrl: releasePageUri ?? installerUri);

        return new UpdateCheckResult(
            UpdateCheckStatus.UpdateAvailable,
            normalizedCurrent,
            info,
            $"Version v{latestVersion.ToString(3)} is available (you have v{normalizedCurrent.ToString(3)}). Would you like to update?");
    }

    public static bool TryExtractExpectedSha256(string? checksumsText, string targetFileName, out string hexSha256)
    {
        hexSha256 = string.Empty;
        if (string.IsNullOrWhiteSpace(checksumsText) || string.IsNullOrWhiteSpace(targetFileName))
        {
            return false;
        }

        string[] lines = checksumsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            string[] parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            string candidateHash = parts[0];
            string candidateName = parts[1].TrimStart('*');
            if (!string.Equals(candidateName, targetFileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (candidateHash.Length == 64 && candidateHash.All(Uri.IsHexDigit))
            {
                hexSha256 = candidateHash.ToLowerInvariant();
                return true;
            }
        }

        return false;
    }

    private static UpdateCheckResult FailedResult(Version current)
        => new(
            UpdateCheckStatus.Failed,
            current,
            null,
            "Couldn't check for updates right now. Please try again later.");
}
