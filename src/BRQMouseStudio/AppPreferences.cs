using System.Text.Json;

namespace BRQMouseStudio;

internal sealed class AppPreferences
{
    public int Version { get; set; } = 1;
    public int MouseAction { get; set; }
    public decimal MouseInterval { get; set; }
    public int MouseUnit { get; set; }
    public int MouseBatchSize { get; set; } = 100;
    public decimal MouseCount { get; set; }
    public bool MouseContinuous { get; set; }
    public int KeyMode { get; set; }
    public int KeyCode { get; set; }
    public decimal KeyInterval { get; set; }
    public decimal KeyDuration { get; set; }
    public decimal KeyCount { get; set; }
    public bool KeyContinuous { get; set; }
    public List<int> KeySequence { get; set; } = [];
    public bool Arabic { get; set; } = true;

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BRQMouseStudio", "settings.json");
    public static AppPreferences? Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(FilePath)) : null; }
        catch { return null; }
    }
    public void Save()
    {
        var folder = Path.GetDirectoryName(FilePath)!; Directory.CreateDirectory(folder);
        var tmp = FilePath + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, FilePath, true);
    }
}
