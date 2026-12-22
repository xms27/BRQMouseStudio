namespace BRQFileSentinel.Core;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BRQ", "FileSentinel");
    public static string Settings => Path.Combine(Root, "settings.json");
    public static string History => Path.Combine(Root, "events.jsonl");
    public static string Quarantine => Path.Combine(Root, "quarantine");
    public static string License => Path.Combine(Root, "license.dat");
    public static void Ensure() { Directory.CreateDirectory(Root); Directory.CreateDirectory(Quarantine); }
}
