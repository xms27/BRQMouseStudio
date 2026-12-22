using System.Collections.Concurrent;
using BRQFileSentinel.Core;

namespace BRQFileSentinel.Infrastructure;

public sealed class FileMonitor : IDisposable
{
    private readonly List<FileSystemWatcher> watchers = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> recent = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, EventKind, Task> onChange;
    private bool disposed;
    public event Action<string>? Error;

    public FileMonitor(IEnumerable<string> roots, Func<string, EventKind, Task> handler, int bufferSize = 16 * 1024)
    {
        onChange = handler;
        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                var watcher = new FileSystemWatcher(Path.GetFullPath(root)) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size, InternalBufferSize = Math.Clamp(bufferSize, 4096, 64 * 1024), EnableRaisingEvents = false };
                watcher.Created += (_, e) => Queue(e.FullPath, EventKind.Created);
                watcher.Changed += (_, e) => Queue(e.FullPath, EventKind.Changed);
                watcher.Deleted += (_, e) => Queue(e.FullPath, EventKind.Deleted);
                watcher.Renamed += (_, e) => { Queue(e.OldFullPath, EventKind.Deleted); Queue(e.FullPath, EventKind.Created); };
                watcher.Error += (_, e) => Error?.Invoke("File watcher overflow or access error; a manual/reconciliation scan is recommended. " + e.GetException().GetType().Name);
                watchers.Add(watcher);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { Error?.Invoke("Could not monitor a configured folder: " + ex.GetType().Name); }
        }
    }

    public void Start() { ObjectDisposedException.ThrowIf(disposed, this); foreach (var watcher in watchers) watcher.EnableRaisingEvents = true; }
    public void Stop() { foreach (var watcher in watchers) watcher.EnableRaisingEvents = false; }

    private void Queue(string path, EventKind kind)
    {
        if (disposed) return;
        var now = DateTimeOffset.UtcNow;
        if (recent.TryGetValue(path, out var last) && now - last < TimeSpan.FromMilliseconds(500)) { recent[path] = now; return; }
        recent[path] = now;
        _ = Task.Run(async () => { try { await Task.Delay(800); await onChange(path, kind); } catch (Exception ex) { Error?.Invoke("File event processing failed: " + ex.GetType().Name); } finally { if (recent.TryGetValue(path, out var at) && DateTimeOffset.UtcNow - at > TimeSpan.FromMinutes(2)) recent.TryRemove(path, out _); } });
    }

    public void Dispose() { disposed = true; foreach (var watcher in watchers) watcher.Dispose(); watchers.Clear(); }
}
