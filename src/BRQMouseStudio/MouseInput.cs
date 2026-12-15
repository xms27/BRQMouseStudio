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

    public static void Execute(MouseAction action)
    {
        if (action is MouseAction.ScrollUp or MouseAction.ScrollDown)
        {
            uint delta = action == MouseAction.ScrollUp ? WheelDelta : unchecked((uint)-WheelDelta);
            Send(new INPUT { type = InputMouse, data = new MOUSEINPUT { mouseData = delta, dwFlags = Wheel } });
            return;
        }
        (uint down, uint up) = action switch
        {
            MouseAction.Left => (LeftDown, LeftUp),
            MouseAction.Right => (RightDown, RightUp),
            MouseAction.Middle => (MiddleDown, MiddleUp),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        Send(new INPUT { type = InputMouse, data = new MOUSEINPUT { dwFlags = down } });
        Send(new INPUT { type = InputMouse, data = new MOUSEINPUT { dwFlags = up } });
    }

    private static void Send(INPUT input)
    {
        if (SendInput(1, [input], Marshal.SizeOf<INPUT>()) != 1)
            throw new InvalidOperationException($"Windows rejected the mouse input (Win32 error {Marshal.GetLastWin32Error()}). The active application may block injected input.");
    }
}
