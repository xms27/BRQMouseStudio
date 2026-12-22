using Microsoft.Win32;

namespace BRQFileSentinel.Infrastructure;

public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "BRQFileSentinel";
    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (!enabled) { key.DeleteValue(ValueName, false); return; }
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path is unavailable.");
        key.SetValue(ValueName, "\"" + exe.Replace("\"", "") + "\"", RegistryValueKind.String);
    }
    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(ValueName) is string value && value.Contains("BRQFileSentinel", StringComparison.OrdinalIgnoreCase);
    }
}
