using System.IO;
using System.Text.Json;

namespace WinTools.Infra;

public sealed class Settings
{
    /// <summary>Device IDs (not names: names repeat and change).</summary>
    public List<string> AudioFavorites { get; set; } = [];
    public string HotkeyDisplay { get; set; } = "Ctrl+Alt+D";
    public string HotkeyAudio { get; set; } = "Ctrl+Alt+A";

    private static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static readonly string FilePath = Path.Combine(AppData, "WinTools", "settings.json");
    // shortcut: settings of the pre-rename "Comuta" build; delete once nobody has it installed
    private static readonly string LegacyPath = Path.Combine(AppData, "Comuta", "settings.json");

    public static Settings Load()
    {
        var path = File.Exists(FilePath) || !File.Exists(LegacyPath) ? FilePath : LegacyPath;
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
