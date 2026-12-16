using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace BRQMouseStudio;

/// <summary>
/// Explicitly controlled local input recording and playback. Low-level hooks observe global input while
/// recording. This cannot reliably detect password fields or other sensitive controls in arbitrary apps;
/// the UI caller must warn users and require an explicit, visible recording session. Events are held in
/// memory only; persistence occurs only when the caller explicitly invokes ExportJson.
/// </summary>
internal sealed class MacroEngine : IDisposable
{
    public const int MaximumEvents = 5000;
    private const int WhMouseLl = 14, WhKeyboardLl = 13;
    private const uint WmQuit = 0x0012, WmLButtonDown = 0x0201, WmRButtonDown = 0x0204,
        WmMButtonDown = 0x0207, WmMouseWheel = 0x020A, WmKeyDown = 0x0100, WmKeyUp = 0x0101,
        WmSysKeyDown = 0x0104, WmSysKeyUp = 0x0105;
    private const uint LlkhfInjected = 0x10;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private readonly object sync = new();
    private readonly List<MacroEvent> events = [];
    private readonly HookProc mouseProc;
    private readonly HookProc keyboardProc;
    private Thread? hookThread;
    private uint hookThreadId;
    private IntPtr mouseHook, keyboardHook;
    private Stopwatch? recorderClock;
    private long lastTimestamp;
    private bool recording, disposed;
    private Task? playbackTask;
    private CancellationTokenSource? playbackCts;

    public MacroEngine() { mouseProc = MouseCallback; keyboardProc = KeyboardCallback; }

    public bool IsRecording { get { lock (sync) return recording; } }
    public IReadOnlyList<MacroEvent> Events { get { lock (sync) return events.ToArray(); } }
    public event EventHandler? RecordingStopped;

    /// <summary>Installs visible-session global hooks and clears the current in-memory event list.</summary>
    public void StartRecording()
    {
        ThrowIfDisposed();
        lock (sync)
        {
            if (recording) throw new InvalidOperationException("Recording is already active.");
            if (playbackTask is { IsCompleted: false }) throw new InvalidOperationException("Stop playback before recording.");
            events.Clear(); recording = true; recorderClock = Stopwatch.StartNew(); lastTimestamp = 0;
        }
        using var ready = new ManualResetEventSlim();
        Exception? startupError = null;
        hookThread = new Thread(() => HookThreadMain(ready, e => startupError = e)) { IsBackground = true, Name = "BRQ macro hooks" };
        hookThread.SetApartmentState(ApartmentState.STA);
        hookThread.Start();
        if (!ready.Wait(TimeSpan.FromSeconds(5)))
        {
            StopRecording(); throw new TimeoutException("Windows input hooks did not initialize.");
        }
        if (startupError is not null) { StopRecording(); throw new InvalidOperationException("Unable to install Windows input hooks.", startupError); }
    }

    /// <summary>Explicitly unhooks and ends recording.</summary>
    public void StopRecording()
    {
        Thread? thread;
        lock (sync)
        {
            if (!recording && hookThread is null) return;
            recording = false; recorderClock?.Stop(); thread = hookThread;
            if (hookThreadId != 0) PostThreadMessage(hookThreadId, WmQuit, UIntPtr.Zero, IntPtr.Zero);
        }
        if (thread is not null && thread != Thread.CurrentThread) thread.Join(TimeSpan.FromSeconds(3));
        lock (sync) { hookThread = null; hookThreadId = 0; }
        RecordingStopped?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Play a snapshot of events asynchronously for the requested number of passes, or continuously if requested.</summary>
    public Task PlayAsync(int count = 1, bool continuous = false, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (!continuous && count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        StopRecording();
        lock (sync)
        {
            if (playbackTask is { IsCompleted: false }) throw new InvalidOperationException("Playback is already active.");
            var snapshot = events.ToArray();
            ValidateEvents(snapshot);
            playbackCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            playbackTask = PlaybackCoreAsync(snapshot, count, continuous, playbackCts.Token);
            return playbackTask;
        }
    }

    public void StopPlayback() { lock (sync) playbackCts?.Cancel(); }

    private static async Task PlaybackCoreAsync(MacroEvent[] sequence, int count, bool continuous, CancellationToken token)
    {
        var held = new HashSet<Keys>();
        try
        {
            if (sequence.Length == 0) return;
            int pass = 0;
            while (continuous || pass < count)
            {
                long previous = 0;
                foreach (var item in sequence)
                {
                    token.ThrowIfCancellationRequested();
                    if (item.DelayMs > 0) await Task.Delay(item.DelayMs, token).ConfigureAwait(false);
                    previous += item.DelayMs;
                    switch (item.Type)
                    {
                        case MacroEventType.Mouse:
                            if (item.Code == "WheelUp") MouseInput.Execute(MouseAction.ScrollUp);
                            else if (item.Code == "WheelDown") MouseInput.Execute(MouseAction.ScrollDown);
                            else if (item.Code is "LeftDown" or "RightDown" or "MiddleDown")
                            {
                                SetCursorPos(item.X, item.Y);
                                MouseInput.Execute(item.Code == "LeftDown" ? MouseAction.Left : item.Code == "RightDown" ? MouseAction.Right : MouseAction.Middle);
                            }
                            break;
                        case MacroEventType.KeyDown:
                            var down = ParseSupportedKey(item.Code); KeyboardInput.KeyDown(down); held.Add(down); break;
                        case MacroEventType.KeyUp:
                            var up = ParseSupportedKey(item.Code); KeyboardInput.KeyUp(up); held.Remove(up); break;
                        default: throw new InvalidDataException("Unsupported macro event type.");
                    }
                }
                pass++;
            }
        }
        finally
        {
            foreach (var key in held) { try { KeyboardInput.KeyUp(key); } catch { } }
            KeyboardInput.ReleaseAll();
        }
    }

    public void ExportJson(string path)
    {
        ValidatePath(path);
        MacroEvent[] snapshot;
        lock (sync) snapshot = events.ToArray();
        ValidateEvents(snapshot);
        File.WriteAllText(path, JsonSerializer.Serialize(new MacroDocument(1, snapshot), JsonOptions));
    }

    public void ImportJson(string path)
    {
        ThrowIfDisposed(); ValidatePath(path);
        var document = JsonSerializer.Deserialize<MacroDocument>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException("Macro file is empty or invalid.");
        if (document.Version != 1 || document.Events is null) throw new InvalidDataException("Unsupported macro format.");
        ValidateEvents(document.Events);
        lock (sync)
        {
            if (recording || playbackTask is { IsCompleted: false }) throw new InvalidOperationException("Stop recording or playback before importing.");
            events.Clear(); events.AddRange(document.Events);
        }
    }

    /// <summary>Replaces the in-memory sequence after explicit user editing in the visible editor.</summary>
    public void ReplaceEvents(IEnumerable<MacroEvent> replacement)
    {
        ThrowIfDisposed();
        var next = replacement.ToArray();
        ValidateEvents(next);
        lock (sync)
        {
            if (recording || playbackTask is { IsCompleted: false })
                throw new InvalidOperationException("Stop recording or playback before editing the macro.");
            events.Clear(); events.AddRange(next);
        }
    }

    private void HookThreadMain(ManualResetEventSlim ready, Action<Exception?> reportStartup)
    {
        hookThreadId = GetCurrentThreadId();
        try
        {
            mouseHook = SetWindowsHookEx(WhMouseLl, mouseProc, GetModuleHandle(null), 0);
            keyboardHook = SetWindowsHookEx(WhKeyboardLl, keyboardProc, GetModuleHandle(null), 0);
            if (mouseHook == IntPtr.Zero || keyboardHook == IntPtr.Zero)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            reportStartup(null); ready.Set();
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
        }
        catch (Exception ex) { reportStartup(ex); ready.Set(); }
        finally
        {
            if (mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
            if (keyboardHook != IntPtr.Zero) { UnhookWindowsHookEx(keyboardHook); keyboardHook = IntPtr.Zero; }
            lock (sync) { recording = false; hookThreadId = 0; }
        }
    }

    private IntPtr MouseCallback(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && IsRecording)
        {
            var m = Marshal.PtrToStructure<MouseHookData>(data);
            var type = unchecked((uint)message.ToInt64()) switch
            {
                WmLButtonDown => "LeftDown", WmRButtonDown => "RightDown", WmMButtonDown => "MiddleDown",
                WmMouseWheel => (short)(m.MouseData >> 16) >= 0 ? "WheelUp" : "WheelDown", _ => null
            };
            if (type is not null) Append(MacroEventType.Mouse, type, m.Point.X, m.Point.Y);
        }
        return CallNextHookEx(mouseHook, code, message, data);
    }

    private IntPtr KeyboardCallback(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && IsRecording)
        {
            var k = Marshal.PtrToStructure<KeyboardHookData>(data);
            uint msg = unchecked((uint)message.ToInt64());
            if ((k.Flags & LlkhfInjected) == 0 && msg is WmKeyDown or WmSysKeyDown or WmKeyUp or WmSysKeyUp)
            {
                var key = (Keys)(k.VirtualKey & 0xffff);
                if (IsSupportedKey(key)) Append(msg is WmKeyDown or WmSysKeyDown ? MacroEventType.KeyDown : MacroEventType.KeyUp, key.ToString(), 0, 0);
            }
        }
        return CallNextHookEx(keyboardHook, code, message, data);
    }

    private bool IsRecording { get { lock (sync) return recording; } }
    private void Append(MacroEventType type, string code, int x, int y)
    {
        lock (sync)
        {
            if (!recording || events.Count >= MaximumEvents) return;
            long now = recorderClock?.ElapsedMilliseconds ?? 0;
            events.Add(new MacroEvent(type, code, x, y, (int)Math.Clamp(now - lastTimestamp, 0, int.MaxValue)));
            lastTimestamp = now;
            if (events.Count == MaximumEvents) ThreadPool.QueueUserWorkItem(_ => StopRecording());
        }
    }

    private static bool IsSupportedKey(Keys key) => key != Keys.None && Enum.IsDefined(key) && key is not (Keys.LWin or Keys.RWin or Keys.ProcessKey or Keys.Packet);
    private static Keys ParseSupportedKey(string code)
    {
        if (!Enum.TryParse<Keys>(code, false, out var key) || !IsSupportedKey(key)) throw new InvalidDataException($"Unsupported key code: {code}");
        return key;
    }
    private static void ValidateEvents(IReadOnlyList<MacroEvent> items)
    {
        if (items.Count > MaximumEvents) throw new InvalidDataException($"Macros may contain at most {MaximumEvents} events.");
        foreach (var e in items)
        {
            if (e is null || e.DelayMs < 0 || e.Code is null) throw new InvalidDataException("Macro event contains invalid values.");
            switch (e.Type)
            {
                case MacroEventType.Mouse when e.Code is "LeftDown" or "RightDown" or "MiddleDown" or "WheelUp" or "WheelDown": break;
                case MacroEventType.KeyDown or MacroEventType.KeyUp: ParseSupportedKey(e.Code); break;
                default: throw new InvalidDataException("Macro event type or mouse code is unsupported.");
            }
        }
    }
    private static void ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".brqmacro.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Macro paths must end with .brqmacro.json.", nameof(path));
    }
    private void ThrowIfDisposed() { if (disposed) throw new ObjectDisposedException(nameof(MacroEngine)); }
    public void Dispose()
    {
        if (disposed) return;
        StopRecording(); StopPlayback();
        try { playbackTask?.GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
        playbackCts?.Dispose(); disposed = true;
    }

    private sealed record MacroDocument(int Version, MacroEvent[]? Events);
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseHookData { public Point Point; public uint MouseData, Flags, Time; public UIntPtr ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardHookData { public uint VirtualKey, ScanCode, Flags, Time; public UIntPtr ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr HWnd; public uint Value; public UIntPtr WParam; public IntPtr LParam; public uint Time; public Point Point; }
    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern int GetMessage(out Message message, IntPtr window, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool PostThreadMessage(uint threadId, uint message, UIntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetCursorPos(int x, int y);
}

internal enum MacroEventType { Mouse, KeyDown, KeyUp }
internal sealed record MacroEvent(MacroEventType Type, string Code, int X, int Y, int DelayMs);
