using System.Text.Json;

namespace Convy.Core;

public enum OutputMode { NextToOriginal, AskEachTime, FixedFolder }

public enum NameNoteMode { Profile, Custom, None }

public sealed class AppSettings
{
    public int HoldMilliseconds { get; set; } = LayoutMetrics.DefaultHoldMilliseconds;
    public bool Autostart { get; set; }
    public string? FfmpegPath { get; set; }
    public bool Paused { get; set; }

    /// <summary>Wohin die Umwandlung gespeichert wird. Standard: neben das Original.</summary>
    public OutputMode OutputMode { get; set; } = OutputMode.NextToOriginal;
    public string? OutputFolder { get; set; }

    /// <summary>Kurzer Vermerk im Dateinamen, was geändert wurde.</summary>
    public NameNoteMode NameNote { get; set; } = NameNoteMode.Profile;
    public string CustomNote { get; set; } = "_convy";

    public bool CheckForUpdates { get; set; } = true;
    public bool InstallUpdatesAutomatically { get; set; } = true;
    public DateTime? LastUpdateCheckUtc { get; set; }

    public bool ShowProgressWindow { get; set; } = true;
    public bool NotifyWhenDone { get; set; } = true;

    public void Normalize()
    {
        HoldMilliseconds = Math.Clamp(HoldMilliseconds, LayoutMetrics.MinHoldMilliseconds, LayoutMetrics.MaxHoldMilliseconds);
        if (string.IsNullOrWhiteSpace(FfmpegPath)) FfmpegPath = null;
        if (string.IsNullOrWhiteSpace(OutputFolder)) OutputFolder = null;
        if (CustomNote is null) CustomNote = "_convy";
        if (OutputMode == OutputMode.FixedFolder && OutputFolder is null) OutputMode = OutputMode.NextToOriginal;
    }
}

public static class SettingsStore
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public static bool Exists(string directory) => File.Exists(Path.Combine(directory, "settings.json"));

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
