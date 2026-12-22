using System.Text.Json.Serialization;

namespace BRQFileSentinel.Core;

public enum EventKind { Created, Changed, Deleted, ScanCompleted, Quarantined, Restored, License, Error, Schedule }
public enum FindingSeverity { None, Informational, Review, High }
public sealed record SentinelEvent(DateTimeOffset At, EventKind Kind, string Path, string Message, string? Sha256 = null, FindingSeverity Severity = FindingSeverity.None);
public sealed record ScanResult(string Path, long Size, string Sha256, DateTimeOffset ScannedAt, IReadOnlyList<Finding> Findings, string Status);
public sealed record Finding(string RuleId, FindingSeverity Severity, string Title, string Detail);
public sealed record QuarantineItem(string Id, string OriginalPath, string StoredPath, string Sha256, long Size, DateTimeOffset QuarantinedAt, string Reason);
public sealed record SentinelSettings
{
    public List<string> MonitoredFolders { get; init; } = new() { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
    public List<string> Exclusions { get; init; } = new();
    public bool RealTimeEnabled { get; init; }
    public bool StartWithWindows { get; init; }
    public int MaxFileMegabytes { get; init; } = 200;
    public int ScheduleIntervalHours { get; init; } = 24;
    public DateTimeOffset? LastScheduledScanUtc { get; init; }
    public string Language { get; init; } = "ar";
}
public enum Edition { FreeTrial, Starter, Pro, Ultimate }
public sealed record LicenseState(bool IsValid, string? Edition, DateTimeOffset? ExpiresAt, string? Message)
{
    public bool AllowsRealtime => IsValid && Edition is "free-trial" or "starter" or "pro" or "ultimate";
    public bool AllowsSchedules => IsValid && Edition is "pro" or "ultimate";
    public bool AllowsMultiFolder => IsValid && Edition is "pro" or "ultimate";
    public bool AllowsQuarantine => IsValid && Edition is "pro" or "ultimate";
    public static LicenseState Invalid(string? message = null) => new(false, null, null, message);
}
