namespace MouseMover.Core.Lifecycle;

public enum NoticeSeverity
{
    Info,
    Warning,
}

public sealed record UserNotice(NoticeSeverity Severity, string Message);
