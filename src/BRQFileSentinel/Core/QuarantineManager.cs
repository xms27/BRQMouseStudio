using System.Security.Cryptography;
using System.Text.Json;
using BRQFileSentinel.Infrastructure;

namespace BRQFileSentinel.Core;

public sealed class QuarantineManager(LocalStore store)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string Index => Path.Combine(AppPaths.Quarantine, "index.jsonl");

    public async Task<QuarantineItem> QuarantineAsync(ScanResult scan, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scan.Sha256)) throw new InvalidOperationException("A verified scan hash is required before quarantine.");
        string source = Path.GetFullPath(scan.Path);
        if (!File.Exists(source) || (File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new IOException("Source is missing or is a reparse point.");
        await Gate.WaitAsync(ct);
        string id = Guid.NewGuid().ToString("N");
        string temp = Path.Combine(AppPaths.Quarantine, id + ".tmp");
        string stored = Path.Combine(AppPaths.Quarantine, id + ".qtn");
        try
        {
            var pre = await HashFileAsync(source, ct);
            if (!FixedEquals(pre, scan.Sha256)) throw new IOException("File changed since the scan. Scan it again before quarantining.");
            await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
                await input.CopyToAsync(output, ct);
            var copyHash = await HashFileAsync(temp, ct);
            var sourceHash = await HashFileAsync(source, ct);
            if (!FixedEquals(copyHash, scan.Sha256) || !FixedEquals(sourceHash, scan.Sha256)) throw new IOException("The source changed or the quarantine copy failed verification; original was not removed.");
            File.Move(temp, stored);
            var item = new QuarantineItem(id, source, stored, copyHash, new FileInfo(stored).Length, DateTimeOffset.UtcNow, string.Join("; ", scan.Findings.Select(f => f.Title)));
            await AppendIndexAsync(item, ct);
            // Keep the original if indexing fails; deletion happens only after the recovery record exists.
            File.Delete(source);
            await store.AppendEventAsync(new(item.QuarantinedAt, EventKind.Quarantined, source, "Moved to local quarantine after integrity verification.", copyHash, scan.Findings.MaxBy(x => x.Severity)?.Severity ?? FindingSeverity.None), ct);
            return item;
        }
        catch { try { if (File.Exists(temp)) File.Delete(temp); } catch { } throw; }
        finally { Gate.Release(); }
    }

    public async Task<IReadOnlyList<QuarantineItem>> ListAsync(CancellationToken ct = default)
    {
        if (!File.Exists(Index)) return Array.Empty<QuarantineItem>();
        var list = new List<QuarantineItem>();
        foreach (var line in await File.ReadAllLinesAsync(Index, ct)) try { var q = JsonSerializer.Deserialize<QuarantineItem>(line); if (q is not null && File.Exists(q.StoredPath)) list.Add(q); } catch (JsonException) { }
        return list.OrderByDescending(x => x.QuarantinedAt).ToArray();
    }

    public async Task RestoreAsync(string id, string destination, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var item = (await ListAsync(ct)).SingleOrDefault(x => x.Id == id) ?? throw new FileNotFoundException("Quarantined item was not found.");
            string target = Path.GetFullPath(destination);
            if (File.Exists(target) || Directory.Exists(target)) throw new IOException("Destination already exists; no file was overwritten.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var hash = await HashFileAsync(item.StoredPath, ct);
            if (!FixedEquals(hash, item.Sha256)) throw new CryptographicException("Quarantine item integrity check failed; restore was refused.");
            string temp = target + ".brq-restore-" + Guid.NewGuid().ToString("N");
            try
            {
                await using (var input = new FileStream(item.StoredPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous))
                await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough)) await input.CopyToAsync(output, ct);
                if (!FixedEquals(await HashFileAsync(temp, ct), item.Sha256)) throw new CryptographicException("Restored copy failed integrity verification.");
                File.Move(temp, target);
                File.Delete(item.StoredPath);
                var remaining = (await ListAsync(ct)).Where(x => x.Id != id).ToArray();
                await RewriteIndexAsync(remaining, ct);
                await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.Restored, target, "Restored by user after hash verification.", item.Sha256));
            }
            catch { try { if (File.Exists(temp)) File.Delete(temp); } catch { } throw; }
        }
        finally { Gate.Release(); }
    }

    private static async Task<string> HashFileAsync(string path, CancellationToken ct)
    {
        await using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Convert.ToHexString(await SHA256.HashDataAsync(s, ct)).ToLowerInvariant();
    }
    private static bool FixedEquals(string a, string b) => a.Length == b.Length && CryptographicOperations.FixedTimeEquals(Convert.FromHexString(a), Convert.FromHexString(b));
    private static async Task AppendIndexAsync(QuarantineItem item, CancellationToken ct) => await File.AppendAllTextAsync(Index, JsonSerializer.Serialize(item) + Environment.NewLine, ct);
    private static async Task RewriteIndexAsync(IEnumerable<QuarantineItem> items, CancellationToken ct)
    {
        string temp = Index + ".tmp";
        await File.WriteAllLinesAsync(temp, items.Select(item => JsonSerializer.Serialize(item)), ct);
        File.Move(temp, Index, true);
    }
}
