using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BRQMouseStudio;

internal static class KeyboardInput
{
    private const uint InputKeyboard = 1;
    private const uint KeyUpFlag = 0x0002;
    private static readonly object Sync = new();
    private static readonly HashSet<Keys> HeldKeys = [];

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT keyboard;
        [FieldOffset(0)] public MOUSEINPUT mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    public static void KeyDown(Keys key)
    {
        var normalized = key & Keys.KeyCode;
        if (normalized == Keys.None) throw new ArgumentOutOfRangeException(nameof(key));
        lock (Sync)
        {
            if (HeldKeys.Contains(normalized)) return;
            Send(normalized, keyUp: false);
            HeldKeys.Add(normalized);
        }
    }

    public static void KeyUp(Keys key)
    {
        var normalized = key & Keys.KeyCode;
        if (normalized == Keys.None) return;
        lock (Sync)
        {
            if (!HeldKeys.Contains(normalized)) return;
            Send(normalized, keyUp: true);
            HeldKeys.Remove(normalized);
        }
    }

    public static void Press(Keys key)
    {
        KeyDown(key);
        try { KeyUp(key); }
        catch { ReleaseAll(); throw; }
    }

    public static void ReleaseAll()
    {
        lock (Sync)
        {
            foreach (var key in HeldKeys.ToArray())
            {
                try { Send(key, keyUp: true); HeldKeys.Remove(key); }
                catch { /* Keep tracking a key if Windows rejects its release. */ }
            }
        }
    }

    private static void Send(Keys key, bool keyUp)
    {
        var input = new INPUT
        {
            type = InputKeyboard,
            data = new InputUnion
            {
                keyboard = new KEYBDINPUT
                {
                    wVk = (ushort)key,
                    dwFlags = keyUp ? KeyUpFlag : 0,
                    dwExtraInfo = 0
                }
            }
        };
        if (SendInput(1, [input], Marshal.SizeOf<INPUT>()) != 1)
            throw new InvalidOperationException($"Windows rejected the keyboard input (Win32 error {Marshal.GetLastWin32Error()}). The active application may block injected input.");
    }
}
