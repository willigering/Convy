using System.IO;
using Convy.Core;

namespace Convy.App.Infrastructure;

internal static class AppPaths
{
    public static string ExePath { get; } = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Convy.exe");
    public static string AppDirectory { get; } = Path.GetDirectoryName(ExePath) ?? AppContext.BaseDirectory;
    public static bool IsPortable { get; } = SettingsStore.IsPortable(AppDirectory);
    public static string DataDirectory { get; } = SettingsStore.DataDirectory(IsPortable, AppDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
}
