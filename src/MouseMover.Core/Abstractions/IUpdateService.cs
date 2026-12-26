using MouseMover.Core.Updates;

namespace MouseMover.Core.Abstractions;

/// <summary>
/// Strictly scoped GitHub Releases update checker and SHA-256-verified downloader.
/// Zero telemetry, analytics, or crash uploads.
/// </summary>
public interface IUpdateService
{
    Task<UpdateCheckResult> CheckForUpdatesAsync(Version currentVersion, CancellationToken cancellationToken = default);
    Task<UpdateDownloadResult> DownloadAndVerifyInstallerAsync(UpdateReleaseInfo release, CancellationToken cancellationToken = default);
    bool LaunchVerifiedInstaller(string verifiedInstallerPath);
}
