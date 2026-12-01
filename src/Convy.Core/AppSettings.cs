using System.Text.Json;

namespace Convy.Core;

public sealed class AppSettings
{
    public int HoldMilliseconds { get; set; } = LayoutMetrics.DefaultHoldMilliseconds;
    public bool Autostart { get; set; }
    public string? FfmpegPath { get; set; }
    public bool Paused { get; set; }

    public void Normalize()
    {
        HoldMilliseconds = Math.Clamp(HoldMilliseconds, LayoutMetrics.MinHoldMilliseconds, LayoutMetrics.MaxHoldMilliseconds);
        if (string.IsNullOrWhiteSpace(FfmpegPath)) FfmpegPath = null;
    }
}

public static class SettingsStore
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string DataDirectory(bool portable, string appDirectory, string localAppData)
    {
        if (portable) return Path.Combine(appDirectory, "Convy-Daten");
        return Path.Combine(localAppData, "Convy");
    }

    public static bool IsPortable(string appDirectory)
        => File.Exists(Path.Combine(appDirectory, "portable.txt"));

    public static AppSettings Load(string directory)
    {
        var path = Path.Combine(directory, "settings.json");
        if (!File.Exists(path)) return new AppSettings();
        try
        {
            var json = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            settings.Normalize();
            return settings;
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    public static void Save(string directory, AppSettings settings)
    {
        settings.Normalize();
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "settings.json");
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Copy(tmp, path, overwrite: true);
        File.Delete(tmp);
    }
}
