using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using MouseMover.Core.Abstractions;
using MouseMover.Core.Updates;
using MouseMover.Platform.Windows.Storage;

namespace MouseMover.Platform.Windows.Updates;

/// <summary>
/// Strictly scoped GitHub Releases update checker and SHA-256-verified downloader
/// (Decision 010 / user-authorized amendment to AGENTS.md §7.1).
/// Zero telemetry, analytics, or crash uploads.
/// </summary>
public sealed class GitHubUpdateService : IUpdateService, IDisposable
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/asafked121/mouse-mover/releases?per_page=20";

    private const int MaxRedirects = 5;
    private const long MaxChecksumsBytes = 64 * 1024;          // 64 KB
    private const long MaxInstallerBytes = 150L * 1024 * 1024; // 150 MB

    private readonly HttpClient _httpClient;
    private readonly string _updatesDirectory;
    private bool _disposed;

    public GitHubUpdateService(Version currentVersion, string? updatesDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(currentVersion);
        _updatesDirectory = Path.GetFullPath(updatesDirectory ?? WindowsAppDataPaths.UpdatesDirectory);

        HttpClientHandler handler = new()
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15),
        };
        _httpClient.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("MouseMover", UpdateReleaseParser.NormalizeVersion(currentVersion).ToString(3)));
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(
        Version currentVersion,
        CancellationToken cancellationToken = default)
    {
        Version normalized = UpdateReleaseParser.NormalizeVersion(currentVersion);
        try
        {
            Uri apiUri = new(LatestReleaseApiUrl, UriKind.Absolute);
            using HttpResponseMessage response = await GetWithValidatedRedirectsAsync(apiUri, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Failed,
                    normalized,
                    null,
                    "Couldn't check for updates right now. Please try again later.");
            }

            string json = await ReadCappedStringAsync(response.Content, 1024 * 1024, cancellationToken)
                .ConfigureAwait(false);
            return UpdateReleaseParser.ParseGitHubReleaseJson(json, normalized);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                normalized,
                null,
                "Couldn't check for updates right now. Check your internet connection and try again.");
        }
    }

    public async Task<UpdateDownloadResult> DownloadAndVerifyInstallerAsync(
        UpdateReleaseInfo release,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);

        if (!UpdateReleaseParser.IsAllowedUpdateUri(release.InstallerUrl)
            || !UpdateReleaseParser.IsAllowedUpdateUri(release.ChecksumsUrl))
        {
            return new UpdateDownloadResult(
                Succeeded: false,
                VerifiedFilePath: null,
                PlainEnglishError: "The update download link wasn't recognized as safe, so we stopped.");
        }

        string safeVersion = UpdateReleaseParser.NormalizeVersion(release.Version).ToString(3);
        string finalPath = Path.Combine(_updatesDirectory, $"MouseMover-Setup-{safeVersion}.exe");
        string tempPath = Path.Combine(_updatesDirectory, $"MouseMover-Setup-{safeVersion}.{Guid.NewGuid():N}.exe.tmp");

        try
        {
            Directory.CreateDirectory(_updatesDirectory);

            // 1. Download SHA256SUMS.txt and extract expected digest.
            string checksumsText;
            using (HttpResponseMessage checksumResponse = await GetWithValidatedRedirectsAsync(release.ChecksumsUrl, cancellationToken)
                .ConfigureAwait(false))
            {
                if (!checksumResponse.IsSuccessStatusCode)
                {
                    return new UpdateDownloadResult(false, null, "Couldn't download update verification details. Please try again.");
                }

                checksumsText = await ReadCappedStringAsync(checksumResponse.Content, MaxChecksumsBytes, cancellationToken)
                    .ConfigureAwait(false);
            }

            if (!UpdateReleaseParser.TryExtractExpectedSha256(
                    checksumsText,
                    UpdateReleaseParser.InstallerAssetName,
                    out string expectedHex))
            {
                return new UpdateDownloadResult(false, null, "Couldn't verify the update file list. Please download it manually from GitHub Releases.");
            }

            // 2. Stream installer to a temp sibling file inside %LOCALAPPDATA%\MouseMover\updates\.
            byte[] actualHash;
            using (HttpResponseMessage installerResponse = await GetWithValidatedRedirectsAsync(release.InstallerUrl, cancellationToken)
                .ConfigureAwait(false))
            {
                if (!installerResponse.IsSuccessStatusCode)
                {
                    return new UpdateDownloadResult(false, null, "Couldn't download the update right now. Please try again.");
                }

                using Stream networkStream = await installerResponse.Content.ReadAsStreamAsync(cancellationToken)
                    .ConfigureAwait(false);
                using FileStream fileStream = new(
                    tempPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    options: FileOptions.Asynchronous | FileOptions.SequentialScan);
                using IncrementalHash sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

                byte[] buffer = new byte[81920];
                long totalBytes = 0;
                int bytesRead;
                while ((bytesRead = await networkStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    totalBytes += bytesRead;
                    if (totalBytes > MaxInstallerBytes)
                    {
                        throw new InvalidOperationException("Installer exceeded expected maximum size.");
                    }

                    sha256.AppendData(buffer, 0, bytesRead);
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                }

                await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
                actualHash = sha256.GetHashAndReset();
            }

            // 3. Constant-time SHA-256 verification before trusting or launching the installer.
            byte[] expectedHash = Convert.FromHexString(expectedHex);
            if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
            {
                TryDeleteFile(tempPath);
                return new UpdateDownloadResult(
                    Succeeded: false,
                    VerifiedFilePath: null,
                    PlainEnglishError: "The downloaded update didn't pass the safety check, so it was removed.");
            }

            File.Move(tempPath, finalPath, overwrite: true);
            return new UpdateDownloadResult(Succeeded: true, VerifiedFilePath: finalPath, PlainEnglishError: null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            TryDeleteFile(tempPath);
            return new UpdateDownloadResult(
                Succeeded: false,
                VerifiedFilePath: null,
                PlainEnglishError: "Couldn't download the update right now. Please check your connection and try again.");
        }
    }

    public bool LaunchVerifiedInstaller(string verifiedInstallerPath)
    {
        if (string.IsNullOrWhiteSpace(verifiedInstallerPath))
        {
            return false;
        }

        string fullPath = Path.GetFullPath(verifiedInstallerPath);
        string updatesPrefix = _updatesDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? _updatesDirectory
            : _updatesDirectory + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(updatesPrefix, StringComparison.OrdinalIgnoreCase)
            || !fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(fullPath))
        {
            return false;
        }

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = fullPath,
                UseShellExecute = false,
            };
            Process? started = Process.Start(startInfo);
            return started is not null;
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    private async Task<HttpResponseMessage> GetWithValidatedRedirectsAsync(
        Uri initialUri,
        CancellationToken cancellationToken)
    {
        Uri currentUri = initialUri;
        for (int hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!UpdateReleaseParser.IsAllowedUpdateUri(currentUri))
            {
                throw new InvalidOperationException("Blocked disallowed update host or non-HTTPS URI.");
            }

            HttpResponseMessage response = await _httpClient
                .GetAsync(currentUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found
                or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect)
            {
                Uri? location = response.Headers.Location;
                response.Dispose();

                if (location is null)
                {
                    throw new InvalidOperationException("Redirect response missing Location header.");
                }

                currentUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
                continue;
            }

            return response;
        }

        throw new InvalidOperationException("Too many redirects while checking for updates.");
    }

    private static async Task<string> ReadCappedStringAsync(
        HttpContent content,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        using Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using MemoryStream memory = new();
        byte[] buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (memory.Length + read > maxBytes)
            {
                throw new InvalidOperationException("Response exceeded allowed size limit.");
            }

            memory.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(memory.ToArray());
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup only.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup only.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
    }
}
