using BRQFileSentinel.Infrastructure;

namespace BRQFileSentinel.Core;

public sealed class ScanCoordinator(LocalStore store, StaticScanner scanner)
{
    public event Action<ScanResult>? FileScanned;
    public event Action<string>? Progress;
    private readonly SemaphoreSlim running = new(1, 1);

    public async Task<int> ScanFoldersAsync(IEnumerable<string> roots, IEnumerable<string> exclusions, CancellationToken ct = default)
    {
        if (!await running.WaitAsync(0, ct)) return 0;
        int count = 0;
        try
        {
            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(root)) continue;
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, ReturnSpecialDirectories = false, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System };
                IEnumerable<string> files;
                try { files = Directory.EnumerateFiles(root, "*", options); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Progress?.Invoke("Skipped folder: " + ex.GetType().Name); continue; }
                foreach (string file in files)
                {
                    ct.ThrowIfCancellationRequested();
                    if (PathPolicy.IsExcluded(file, exclusions)) continue;
                    try
                    {
                        var result = await scanner.ScanAsync(file, ct);
                        FileScanned?.Invoke(result);
                        await store.AppendEventAsync(new(result.ScannedAt, EventKind.ScanCompleted, file, result.Findings.FirstOrDefault()?.Title ?? result.Status, result.Sha256, result.Findings.MaxBy(x => x.Severity)?.Severity ?? FindingSeverity.None), ct);
                        count++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { Progress?.Invoke("Skipped unreadable file: " + ex.GetType().Name); }
                    if (count >= 10000) { Progress?.Invoke("Stopped after 10,000 files to limit resource use."); return count; }
                }
            }
            return count;
        }
        finally { running.Release(); }
    }
}
