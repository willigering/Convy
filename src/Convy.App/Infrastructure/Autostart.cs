using Microsoft.Win32;

namespace Convy.App.Infrastructure;

/// <summary>Autostart über HKCU\\...\\Run, ohne Administratorrechte.</summary>
internal static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "Convy";

    public static bool IsEnabled()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string;
        }
        catch { return false; }
    }

    public static void Set(bool enabled, string exePath)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey, true);
            if (k is null) return;
            if (enabled) k.SetValue(Name, "\"" + exePath + "\"");
            else if (k.GetValue(Name) is not null) k.DeleteValue(Name, false);
        }
        catch (Exception ex)
        {
            Log.Error("Autostart konnte nicht geändert werden.", ex);
        }
    }
}
