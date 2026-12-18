using System.Runtime.InteropServices;

namespace BRQMouseStudio;

internal enum MouseAction { Left, Right, Middle, ScrollUp, ScrollDown }

internal static class MouseInput
{
    private const uint InputMouse = 0;
    private const uint LeftDown = 0x0002, LeftUp = 0x0004;
    private const uint RightDown = 0x0008, RightUp = 0x0010;
    private const uint MiddleDown = 0x0020, MiddleUp = 0x0040;
    private const uint Wheel = 0x0800;
    private const int WheelDelta = 120;
    private const int MaxBatchSize = 100;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public MOUSEINPUT data; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public nuint dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    public static void Execute(MouseAction action) => ExecuteBatch(action, 1);

    public static void ExecuteBatch(MouseAction action, int operations)
    {
        if (operations is < 1 or > MaxBatchSize)
            throw new ArgumentOutOfRangeException(nameof(operations), $"Batch size must be between 1 and {MaxBatchSize}.");

        if (action is MouseAction.ScrollUp or MouseAction.ScrollDown)
        {
            uint delta = action == MouseAction.ScrollUp ? WheelDelta : unchecked((uint)-WheelDelta);
            var wheelInputs = new INPUT[operations];
            for (int i = 0; i < wheelInputs.Length; i++)
                wheelInputs[i] = new INPUT { type = InputMouse, data = new MOUSEINPUT { mouseData = delta, dwFlags = Wheel } };
            Send(wheelInputs, null);
            return;
        }

        (uint down, uint up) = action switch
        {
            MouseAction.Left => (LeftDown, LeftUp),
            MouseAction.Right => (RightDown, RightUp),
            MouseAction.Middle => (MiddleDown, MiddleUp),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        var clickInputs = new INPUT[operations * 2];
        for (int i = 0; i < operations; i++)
        {
            clickInputs[i * 2] = new INPUT { type = InputMouse, data = new MOUSEINPUT { dwFlags = down } };
            clickInputs[i * 2 + 1] = new INPUT { type = InputMouse, data = new MOUSEINPUT { dwFlags = up } };
        }
        Send(clickInputs, up);
    }

    private static void Send(INPUT[] inputs, uint? releaseFlag)
    {
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) == inputs.Length) return;

        int error = Marshal.GetLastWin32Error();
        if (releaseFlag is uint flag)
            _ = SendInput(1, [new INPUT { type = InputMouse, data = new MOUSEINPUT { dwFlags = flag } }], Marshal.SizeOf<INPUT>());
        throw new InvalidOperationException($"Windows rejected some mouse input events (Win32 error {error}). The active application may block injected input.");
    }
}
