using System.Text.Json;
using BRQFileSentinel.Core;

namespace BRQFileSentinel.Infrastructure;

public sealed class LocalStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly SemaphoreSlim gate = new(1, 1);

    public LocalStore() => AppPaths.Ensure();

    public async Task<SentinelSettings> LoadSettingsAsync(CancellationToken ct = default)
    {
        try
        {
            if (!File.Exists(AppPaths.Settings)) return new SentinelSettings();
            await using var stream = new FileStream(AppPaths.Settings, FileMode.Open, FileAccess.Read, FileShare.Read);
            return await JsonSerializer.DeserializeAsync<SentinelSettings>(stream, cancellationToken: ct) ?? new SentinelSettings();
        }
        catch (JsonException) { return new SentinelSettings(); }
        catch (IOException) { return new SentinelSettings(); }
        catch (UnauthorizedAccessException) { return new SentinelSettings(); }
    }

    public async Task SaveSettingsAsync(SentinelSettings settings, CancellationToken ct = default)
    {
        AppPaths.Ensure();
        await gate.WaitAsync(ct);
        try
        {
            string temp = AppPaths.Settings + ".tmp";
            await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                await JsonSerializer.SerializeAsync(stream, settings, Json, ct);
            File.Move(temp, AppPaths.Settings, true);
        }
        finally { gate.Release(); }
    }

    public async Task AppendEventAsync(SentinelEvent item, CancellationToken ct = default)
    {
        AppPaths.Ensure();
        await gate.WaitAsync(ct);
        try
        {
            var line = JsonSerializer.Serialize(item) + Environment.NewLine;
            if (File.Exists(AppPaths.History) && new FileInfo(AppPaths.History).Length > 4 * 1024 * 1024)
            {
                string old = AppPaths.History + ".1";
                File.Delete(old);
                File.Move(AppPaths.History, old);
            }
            await File.AppendAllTextAsync(AppPaths.History, line, ct);
        }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<SentinelEvent>> ReadEventsAsync(int limit = 500, CancellationToken ct = default)
    {
        if (!File.Exists(AppPaths.History)) return Array.Empty<SentinelEvent>();
        try
        {
            var lines = await File.ReadAllLinesAsync(AppPaths.History, ct);
            var result = new List<SentinelEvent>(Math.Min(limit, lines.Length));
            foreach (string line in lines.TakeLast(Math.Clamp(limit, 1, 5000)))
            {
                try { var item = JsonSerializer.Deserialize<SentinelEvent>(line); if (item is not null) result.Add(item); }
                catch (JsonException) { }
            }
            result.Reverse();
            return result;
        }
        catch (IOException) { return Array.Empty<SentinelEvent>(); }
        catch (UnauthorizedAccessException) { return Array.Empty<SentinelEvent>(); }
    }
}
