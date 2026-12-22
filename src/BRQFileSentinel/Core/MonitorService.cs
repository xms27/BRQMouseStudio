using BRQFileSentinel.Infrastructure;

namespace BRQFileSentinel.Core;

public sealed class MonitorService(LocalStore store, StaticScanner scanner)
{
    private FileMonitor? monitor;
    public event Action<ScanResult>? ResultReady;
    public event Action<string>? Error;

    public void Start(SentinelSettings settings, LicenseState license)
    {
        Stop();
        if (!license.AllowsRealtime || !settings.RealTimeEnabled) return;
        monitor = new FileMonitor(settings.MonitoredFolders, OnChangeAsync);
        monitor.Error += message => Error?.Invoke(message);
        monitor.Start();
    }
    public void Stop() { monitor?.Dispose(); monitor = null; }

    private async Task OnChangeAsync(string path, EventKind kind)
    {
        var settings = await store.LoadSettingsAsync();
        if (PathPolicy.IsExcluded(path, settings.Exclusions)) return;
        if (kind == EventKind.Deleted)
        {
            await store.AppendEventAsync(new(DateTimeOffset.UtcNow, kind, path, "File deletion observed.")); return;
        }
        if (!File.Exists(path)) return;
        try
        {
            var result = await scanner.ScanAsync(path);
            ResultReady?.Invoke(result);
            var highest = result.Findings.MaxBy(f => f.Severity)?.Severity ?? FindingSeverity.None;
            var summary = string.Join("; ", result.Findings.Where(f => f.Severity != FindingSeverity.None).Select(f => f.Title));
            await store.AppendEventAsync(new(DateTimeOffset.UtcNow, kind, path, string.IsNullOrEmpty(summary) ? result.Status : summary, result.Sha256, highest));
        }
        catch (IOException) { await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.Error, path, "File was unavailable while processing; it may still be changing.")); }
        catch (UnauthorizedAccessException) { await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.Error, path, "Access denied; item was not altered.")); }
    }
}
