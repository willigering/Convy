using System.IO;
namespace Convy.App.Infrastructure;

internal static class Log
{
    static readonly object Gate = new();
    static string? _path;

    public static void Init(string dataDirectory)
    {
        try
        {
            Directory.CreateDirectory(dataDirectory);
            _path = Path.Combine(dataDirectory, "convy.log");
        }
        catch { /* Logging ist optional */ }
    }

    public static void Info(string message) => Write("INFO", message, null);
    public static void Error(string message, Exception? ex = null) => Write("FEHLER", message, ex);

    static void Write(string level, string message, Exception? ex)
    {
        try
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}";
            if (ex is not null) line += " " + ex.GetType().Name + ": " + ex.Message;
            lock (Gate)
            {
                if (_path is not null)
                {
                    TruncateIfHuge(_path);
                    File.AppendAllText(_path, line + Environment.NewLine);
                }
            }
        }
        catch { }
    }

    static void TruncateIfHuge(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Exists && info.Length > 1_000_000) File.WriteAllText(path, string.Empty);
        }
        catch { }
    }
}
