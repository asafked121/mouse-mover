namespace MouseMover.Core.Updates;

public enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    Failed,
}

public sealed record UpdateReleaseInfo(
    Version Version,
    string TagName,
    Uri InstallerUrl,
    Uri ChecksumsUrl,
    Uri ReleasePageUrl);

public sealed record UpdateCheckResult(
    UpdateCheckStatus Status,
    Version CurrentVersion,
    UpdateReleaseInfo? AvailableRelease,
    string PlainEnglishMessage);

public sealed record UpdateDownloadResult(
    bool Succeeded,
    string? VerifiedFilePath,
    string? PlainEnglishError);
