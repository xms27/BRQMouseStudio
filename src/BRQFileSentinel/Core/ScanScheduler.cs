using BRQFileSentinel.Infrastructure;

namespace BRQFileSentinel.Core;

public sealed class ScanScheduler(LocalStore store, ScanCoordinator scans)
{
    private CancellationTokenSource? cts;
    public void Start(SentinelSettings settings, LicenseState license)
    {
        Stop();
        if (!license.AllowsSchedules) return;
        cts = new CancellationTokenSource();
        _ = LoopAsync(settings, cts.Token);
    }
    public void Stop() { try { cts?.Cancel(); } catch { } cts?.Dispose(); cts = null; }
    private async Task LoopAsync(SentinelSettings settings, CancellationToken ct)
    {
        var interval = TimeSpan.FromHours(Math.Clamp(settings.ScheduleIntervalHours, 1, 168));
        var due = settings.LastScheduledScanUtc is null ? TimeSpan.FromMinutes(1) : interval - (DateTimeOffset.UtcNow - settings.LastScheduledScanUtc.Value);
        if (due < TimeSpan.Zero) due = TimeSpan.FromMinutes(1);
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(due, ct);
                await scans.ScanFoldersAsync(settings.MonitoredFolders, settings.Exclusions, ct);
                settings = settings with { LastScheduledScanUtc = DateTimeOffset.UtcNow };
                await store.SaveSettingsAsync(settings, ct);
                await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.Schedule, "", "Scheduled local scan completed."), ct);
                due = interval;
            }
        }
        catch (OperationCanceledException) { }
    }
}
