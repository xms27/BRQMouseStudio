using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BRQMouseStudio;

/// <summary>Screen enumeration, explicit desktop capture, and topology-guarded point clicks.</summary>
internal static class ScreenActions
{
    internal enum ClickAction { Left, Right, Middle }

    internal sealed record ScreenInfo(string DeviceName, Rectangle Bounds, uint DpiX, uint DpiY, bool IsPrimary);

    internal sealed record ScreenCapture(Bitmap Image, Rectangle DesktopBounds, string? ScreenDeviceName,
        IReadOnlyList<ScreenInfo> Topology);

    internal sealed record TargetPoint(string ScreenDeviceName, Rectangle CapturedScreenBounds,
        uint CapturedDpiX, uint CapturedDpiY, double RelativeX, double RelativeY,
        ClickAction Action, int DelayMilliseconds, IReadOnlyList<ScreenInfo> CapturedTopology);

    private static readonly object ExecutionLock = new();

    /// <summary>Returns the current monitor inventory, including per-monitor effective DPI.</summary>
    internal static IReadOnlyList<ScreenInfo> EnumerateScreens()
    {
        return Screen.AllScreens.Select(screen =>
        {
            var bounds = screen.Bounds;
            if (string.IsNullOrWhiteSpace(screen.DeviceName) || bounds.Width <= 0 || bounds.Height <= 0)
                throw new InvalidOperationException("Windows returned invalid display information.");
            var (dpiX, dpiY) = GetDpi(screen);
            return new ScreenInfo(screen.DeviceName, bounds, dpiX, dpiY, screen.Primary);
        }).ToArray();
    }

    /// <summary>Captures the entire virtual desktop; capture occurs only when explicitly called.</summary>
    internal static ScreenCapture CaptureAll()
    {
        var topology = EnumerateScreens();
        if (topology.Count == 0) throw new InvalidOperationException("No displays are available.");
        var bounds = VirtualBounds(topology);
        return Capture(bounds, null, topology);
    }

    /// <summary>Captures one named monitor. The returned bitmap is caller-owned and should be disposed.</summary>
    internal static ScreenCapture CaptureScreen(string deviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceName);
        var topology = EnumerateScreens();
        var screen = topology.SingleOrDefault(s => string.Equals(s.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Display '{deviceName}' is not currently available.");
        return Capture(screen.Bounds, screen.DeviceName, topology);
    }

    /// <summary>Creates a point from an image-relative click position (pixel coordinates in the preview bitmap).</summary>
    internal static TargetPoint CreatePointFromPreviewClick(ScreenCapture capture, Point previewPixel,
        ClickAction action = ClickAction.Left, int delayMilliseconds = 0)
    {
        ArgumentNullException.ThrowIfNull(capture);
        ValidateDelay(delayMilliseconds);
        if (capture.ScreenDeviceName is null)
            throw new InvalidOperationException("Point selection requires a single-screen preview, not the all-desktop preview.");
        if ((uint)previewPixel.X >= (uint)capture.Image.Width || (uint)previewPixel.Y >= (uint)capture.Image.Height)
            throw new ArgumentOutOfRangeException(nameof(previewPixel), "The clicked pixel is outside the preview image.");
        var screen = capture.Topology.Single(s => string.Equals(s.DeviceName, capture.ScreenDeviceName, StringComparison.OrdinalIgnoreCase));
        // Pixel centers avoid mapping the last image pixel exactly beyond the normalized interval.
        var rx = (previewPixel.X + 0.5) / capture.Image.Width;
        var ry = (previewPixel.Y + 0.5) / capture.Image.Height;
        return new TargetPoint(screen.DeviceName, screen.Bounds, screen.DpiX, screen.DpiY,
            rx, ry, action, delayMilliseconds, capture.Topology.ToArray());
    }

    /// <summary>
    /// Waits the point's configured delay and clicks only if the exact captured display topology,
    /// bounds, and DPI still match. The click is mapped to the virtual desktop's absolute input range.
    /// </summary>
    internal static void Execute(TargetPoint point, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(point);
        ValidateDelay(point.DelayMilliseconds);
        if (!double.IsFinite(point.RelativeX) || !double.IsFinite(point.RelativeY) ||
            point.RelativeX < 0 || point.RelativeX > 1 || point.RelativeY < 0 || point.RelativeY > 1)
            throw new ArgumentOutOfRangeException(nameof(point), "Normalized coordinates must be finite and between 0 and 1.");
        if (point.CapturedTopology is null || point.CapturedTopology.Count == 0)
            throw new InvalidOperationException("The point has no captured display topology.");

        if (point.DelayMilliseconds > 0 && cancellationToken.WaitHandle.WaitOne(point.DelayMilliseconds))
            cancellationToken.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
        lock (ExecutionLock)
        {
            var current = EnumerateScreens();
            if (!TopologyMatches(point.CapturedTopology, current))
                throw new InvalidOperationException("Display device, bounds, or DPI topology changed since capture; refusing to click.");
            var screen = current.SingleOrDefault(s => string.Equals(s.DeviceName, point.ScreenDeviceName, StringComparison.OrdinalIgnoreCase));
            if (screen is null || screen.Bounds != point.CapturedScreenBounds ||
                screen.DpiX != point.CapturedDpiX || screen.DpiY != point.CapturedDpiY)
                throw new InvalidOperationException("The target display changed since capture; refusing to click.");

            var x = screen.Bounds.Left + (int)Math.Round(point.RelativeX * (screen.Bounds.Width - 1), MidpointRounding.AwayFromZero);
            var y = screen.Bounds.Top + (int)Math.Round(point.RelativeY * (screen.Bounds.Height - 1), MidpointRounding.AwayFromZero);
            var virtualBounds = VirtualBounds(current);
            var virtualWidth = GetSystemMetrics(SmCxVirtualScreen);
            var virtualHeight = GetSystemMetrics(SmCyVirtualScreen);
            var virtualLeft = GetSystemMetrics(SmXVirtualScreen);
            var virtualTop = GetSystemMetrics(SmYVirtualScreen);
            if (virtualWidth <= 0 || virtualHeight <= 0 || virtualLeft != virtualBounds.Left || virtualTop != virtualBounds.Top ||
                virtualWidth != virtualBounds.Width || virtualHeight != virtualBounds.Height)
                throw new InvalidOperationException("Windows virtual-desktop metrics disagree with the captured displays; refusing to click.");

            var absX = NormalizeAbsolute(x - virtualLeft, virtualWidth);
            var absY = NormalizeAbsolute(y - virtualTop, virtualHeight);
            ClickAt(absX, absY, point.Action);
        }
    }

    private static ScreenCapture Capture(Rectangle bounds, string? deviceName, IReadOnlyList<ScreenInfo> topology)
    {
        var bitmap = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            return new ScreenCapture(bitmap, bounds, deviceName, topology.ToArray());
        }
        catch { bitmap.Dispose(); throw; }
    }

    private static (uint X, uint Y) GetDpi(Screen screen)
    {
        // SHCore GetDpiForMonitor returns effective DPI and lets topology changes be detected.
        var hr = GetDpiForMonitor(MonitorFromPoint(new NativePoint(screen.Bounds.Left + screen.Bounds.Width / 2,
            screen.Bounds.Top + screen.Bounds.Height / 2), 2), 0, out var x, out var y);
        if (hr != 0 || x == 0 || y == 0)
            throw new InvalidOperationException($"Unable to determine DPI for display '{screen.DeviceName}' (HRESULT 0x{hr:X8}).");
        return (x, y);
    }

    private static Rectangle VirtualBounds(IReadOnlyList<ScreenInfo> screens)
    {
        var left = screens.Min(s => s.Bounds.Left); var top = screens.Min(s => s.Bounds.Top);
        var right = screens.Max(s => s.Bounds.Right); var bottom = screens.Max(s => s.Bounds.Bottom);
        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    private static bool TopologyMatches(IReadOnlyList<ScreenInfo> captured, IReadOnlyList<ScreenInfo> current)
    {
        if (captured.Count != current.Count) return false;
        foreach (var old in captured)
        {
            var now = current.SingleOrDefault(s => string.Equals(s.DeviceName, old.DeviceName, StringComparison.OrdinalIgnoreCase));
            if (now is null || now.Bounds != old.Bounds || now.DpiX != old.DpiX || now.DpiY != old.DpiY || now.IsPrimary != old.IsPrimary)
                return false;
        }
        return true;
    }

    private static int NormalizeAbsolute(int offset, int extent)
    {
        if (extent <= 1) return 0;
        return (int)Math.Round(Math.Clamp(offset, 0, extent - 1) * 65535.0 / (extent - 1), MidpointRounding.AwayFromZero);
    }

    private static void ValidateDelay(int delay)
    {
        if (delay < 0 || delay > 86_400_000) throw new ArgumentOutOfRangeException(nameof(delay), "Delay must be between 0 and 24 hours.");
    }

    private static void ClickAt(int x, int y, ClickAction action)
    {
        var (down, up) = action switch
        {
            ClickAction.Left => (0x0002u, 0x0004u),
            ClickAction.Right => (0x0008u, 0x0010u),
            ClickAction.Middle => (0x0020u, 0x0040u),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        var pressed = false;
        try
        {
            SendMouse(x, y, MouseMove | Absolute | VirtualDesk);
            SendMouse(x, y, MouseMove | Absolute | VirtualDesk | down);
            pressed = true;
        }
        finally
        {
            if (pressed) SendMouse(x, y, MouseMove | Absolute | VirtualDesk | up);
        }
    }

    private static void SendMouse(int x, int y, uint flags)
    {
        var input = new Input { Type = InputMouse, Data = new InputUnion { Mouse = new MouseInput { Dx = x, Dy = y, Flags = flags } } };
        if (SendInput(1, [input], Marshal.SizeOf<Input>()) != 1)
            throw new InvalidOperationException($"Windows rejected mouse input (Win32 error {Marshal.GetLastWin32Error()}).");
    }

    private const int SmCxVirtualScreen = 78, SmCyVirtualScreen = 79, SmXVirtualScreen = 76, SmYVirtualScreen = 77;
    private const uint InputMouse = 0, MouseMove = 0x0001, Absolute = 0x8000, VirtualDesk = 0x4000;
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; public NativePoint(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { public int Dx, Dy; public uint MouseData, Flags, Time; public nuint ExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion { [FieldOffset(0)] public MouseInput Mouse; }
    // INPUT has pointer-aligned union storage: 40 bytes on x64 and 28 on x86.
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public InputUnion Data; }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, [In] Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(NativePoint point, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int dpiType, out uint dpiX, out uint dpiY);
}
