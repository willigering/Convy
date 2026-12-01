using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Convy.App.Infrastructure;
using Convy.Core;

namespace Convy.App.Native;

internal sealed record LocatedFile(string Path, RectD BoundsPhysical, string DisplayName, bool BoundsAreExact);

/// <summary>
/// Ermittelt die Datei unter dem Mauszeiger im Explorer oder auf dem Desktop
/// über UI Automation und die Shell-COM-Schnittstellen.
/// </summary>
internal static class FileLocator
{
    public static LocatedFile? TryGetFileAt(int physicalX, int physicalY)
    {
        try
        {
            var hwnd = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = physicalX, Y = physicalY });
            var role = ClassifyWindow(hwnd);
            if (role == WindowRole.Other) return null;

            string? folder = role == WindowRole.Desktop ? DesktopFolder() : null;
            folder ??= TryGetExplorerFolder(hwnd);

            string? name = null;
            RectD? rect = null;
            TryUiAutomation(physicalX, physicalY, out name, out rect);

            if (folder is not null && name is not null)
            {
                var path = ResolveInFolder(folder, name);
                if (path is not null)
                    return new LocatedFile(path, rect ?? FallbackRect(physicalX, physicalY), System.IO.Path.GetFileName(path), rect is not null);
            }

            if (role == WindowRole.Desktop && name is not null)
            {
                foreach (var desktop in DesktopFolders())
                {
                    var path = ResolveInFolder(desktop, name);
                    if (path is not null)
                        return new LocatedFile(path, rect ?? FallbackRect(physicalX, physicalY), System.IO.Path.GetFileName(path), rect is not null);
                }
            }

            // Fallback: genau eine ausgewählte Datei im Explorer-Fenster
            if (folder is not null)
            {
                var selected = TryGetSingleSelectedFile(hwnd, folder);
                if (selected is not null)
                    return new LocatedFile(selected, rect ?? FallbackRect(physicalX, physicalY), System.IO.Path.GetFileName(selected), rect is not null);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Datei unter dem Zeiger konnte nicht ermittelt werden.", ex);
        }
        return null;
    }

    public static RectD FallbackRect(int physicalX, int physicalY)
        => RectD.FromCenter(physicalX, physicalY, 64, 80);

    enum WindowRole { Other, Explorer, Desktop }

    static WindowRole ClassifyWindow(IntPtr hwnd)
    {
        foreach (var current in NativeMethods.WalkUp(hwnd))
        {
            var cls = NativeMethods.GetClass(current);
            if (cls is "CabinetWClass" or "ExploreWClass") return WindowRole.Explorer;
            if (cls is "Progman" or "WorkerW" or "SysListView32") return WindowRole.Desktop;
        }
        var root = NativeMethods.WalkRoot(hwnd);
        var rootClass = NativeMethods.GetClass(root);
        if (rootClass is "CabinetWClass" or "ExploreWClass") return WindowRole.Explorer;
        if (rootClass is "Progman" or "WorkerW") return WindowRole.Desktop;
        return WindowRole.Other;
    }

    static void TryUiAutomation(int x, int y, out string? name, out RectD? rect)
    {
        name = null;
        rect = null;
        try
        {
            var el = AutomationElement.FromPoint(new System.Windows.Point(x, y));
            if (el is null) return;
            name = CleanAutomationName(el.Current.Name);
            var br = el.Current.BoundingRectangle;
            if (!br.IsEmpty && br.Width > 1 && br.Height > 1)
                rect = new RectD(br.X, br.Y, br.Width, br.Height);
        }
        catch (Exception ex)
        {
            Log.Error("UI Automation FromPoint fehlgeschlagen.", ex);
        }
    }

    static string? CleanAutomationName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var name = raw.Trim();
        // Manche Explorer-Elemente hängen den Typ an, z. B. „Garten.mp4 MP4-Datei“
        var cut = name.IndexOf("\n", StringComparison.Ordinal);
        if (cut > 0) name = name[..cut].Trim();
        return name.Length == 0 ? null : name;
    }

    static string? TryGetExplorerFolder(IntPtr hwnd)
    {
        try
        {
            var root = NativeMethods.WalkRoot(hwnd);
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null) return null;
            dynamic shell = Activator.CreateInstance(shellType)!;
            var windows = shell.Windows();
            var count = (int)windows.Count;
            for (var i = 0; i < count; i++)
            {
                try
                {
                    dynamic window = windows.Item(i);
                    int handle;
                    try { handle = (int)window.HWND; }
                    catch { continue; }
                    if (handle != root.ToInt32() && handle != hwnd.ToInt32()) continue;
                    var path = FolderPathFromWindow(window);
                    if (path is not null) return path;
                }
                catch { /* einzelnes Fenster überspringen */ }
            }
        }
        catch (Exception ex)
        {
            Log.Error("IShellWindows-Abfrage fehlgeschlagen.", ex);
        }
        return null;
    }

    static string? TryGetSingleSelectedFile(IntPtr hwnd, string folder)
    {
        try
        {
            var root = NativeMethods.WalkRoot(hwnd);
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null) return null;
            dynamic shell = Activator.CreateInstance(shellType)!;
            var windows = shell.Windows();
            var count = (int)windows.Count;
            for (var i = 0; i < count; i++)
            {
                try
                {
                    dynamic window = windows.Item(i);
                    int handle;
                    try { handle = (int)window.HWND; }
                    catch { continue; }
                    if (handle != root.ToInt32() && handle != hwnd.ToInt32()) continue;
                    dynamic document = window.Document;
                    dynamic selected = document.SelectedItems();
                    if ((int)selected.Count != 1) return null;
                    dynamic item = selected.Item(0);
                    var path = item.Path as string;
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            Log.Error("Auswahl im Explorer konnte nicht gelesen werden.", ex);
        }
        return null;
    }

    static string? FolderPathFromWindow(dynamic window)
    {
        try
        {
            var url = window.LocationURL as string;
            if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                var local = uri.LocalPath;
                if (Directory.Exists(local)) return local;
            }
        }
        catch { }
        try
        {
            dynamic document = window.Document;
            dynamic folder = document.Folder;
            dynamic self = folder.Self;
            var path = self.Path as string;
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path)) return path;
        }
        catch { }
        return null;
    }

    static string DesktopFolder()
        => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    static IEnumerable<string> DesktopFolders()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        })
        {
            if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p) && seen.Add(p))
                yield return p;
        }
    }

    public static string? ResolveInFolder(string folder, string displayName)
    {
        if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(displayName)) return null;
        try
        {
            var direct = System.IO.Path.Combine(folder, displayName);
            if (File.Exists(direct)) return direct;

            // Versteckte Endungen: „Garten“ → „Garten.mp4“
            var matches = Directory.GetFiles(folder, displayName + ".*")
                .Where(File.Exists)
                .ToArray();
            if (matches.Length == 1) return matches[0];

            // Groß/Kleinschreibung und abschließende Leerzeichen
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                var name = System.IO.Path.GetFileName(file);
                if (name.Equals(displayName, StringComparison.OrdinalIgnoreCase)) return file;
                if (System.IO.Path.GetFileNameWithoutExtension(file).Equals(displayName, StringComparison.OrdinalIgnoreCase)
                    && matches.Length == 0)
                {
                    // erst merken, später nur zurückgeben wenn eindeutig – hier direkt, wenn wir später zählen
                }
            }

            string? unique = null;
            var count = 0;
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                if (System.IO.Path.GetFileNameWithoutExtension(file).Equals(displayName, StringComparison.OrdinalIgnoreCase))
                {
                    unique = file;
                    count++;
                    if (count > 1) return null;
                }
            }
            return count == 1 ? unique : null;
        }
        catch (Exception ex)
        {
            Log.Error("Dateiname im Ordner konnte nicht aufgelöst werden: " + folder, ex);
            return null;
        }
    }
}
