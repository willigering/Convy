using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using Convy.App.Infrastructure;
using Convy.Core;

namespace Convy.App.Services;

/// <summary>
/// Sucht auf GitHub nach neuen Releases, lädt die EXE herunter, prüft die Prüfsumme und tauscht
/// die laufende Datei aus (Windows erlaubt das Umbenennen einer laufenden EXE).
/// </summary>
internal sealed class UpdateService
{
    public const string Repository = "willigering/Convy";
    static readonly HttpClient Http = CreateClient();

    readonly Version _current;
    public ReleaseInfo? Available { get; private set; }
    public bool Installed { get; private set; }
    public string? InstalledVersionText { get; private set; }

    public UpdateService(Version current) => _current = current;

    static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Convy-Updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Löscht Reste eines früheren Updates.</summary>
    public static void CleanupOld()
    {
        foreach (var f in new[] { AppPaths.ExePath + ".old", Path.Combine(AppPaths.DataDirectory, "update", "Convy.new.exe") })
        {
            try { if (File.Exists(f)) File.Delete(f); } catch { /* wird beim nächsten Start erneut versucht */ }
        }
    }

    public async Task<ReleaseInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest", ct).ConfigureAwait(false);
            var info = ReleaseParser.Parse(json);
            Available = info is not null && ReleaseParser.IsNewer(info.Version, _current) ? info : null;
            Log.Info(Available is null ? "Kein neues Update gefunden." : "Update verfügbar: " + Available.Tag);
            return Available;
        }
        catch (Exception ex)
        {
            Log.Error("Update-Suche fehlgeschlagen.", ex);
            return null;
        }
    }

    public bool CanReplaceInPlace()
    {
        try
        {
            if (string.Equals(Path.GetFileNameWithoutExtension(AppPaths.ExePath), "dotnet", StringComparison.OrdinalIgnoreCase)) return false;
            var probe = Path.Combine(AppPaths.AppDirectory, ".convy-write-test");
            File.WriteAllText(probe, "x");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Lädt das Update, prüft es und ersetzt die EXE. Wirksam beim nächsten Start.</summary>
    public async Task<bool> DownloadAndInstallAsync(IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var info = Available;
        if (info is null || Installed) return Installed;
        if (!CanReplaceInPlace())
        {
            Log.Error("Update nicht möglich: Ordner der EXE ist nicht beschreibbar.");
            return false;
        }
        var dir = Path.Combine(AppPaths.DataDirectory, "update");
        Directory.CreateDirectory(dir);
        var staged = Path.Combine(dir, "Convy.new.exe");
        try
        {
            using (var resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? info.Size;
                await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var dst = File.Create(staged);
                var buffer = new byte[81920];
                long read = 0;
                int n;
                while ((n = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                    read += n;
                    if (total > 0) progress?.Report((double)read / total);
                }
            }

            if (info.Size > 0 && new FileInfo(staged).Length != info.Size)
                throw new InvalidDataException("Die heruntergeladene Datei hat die falsche Größe.");

            if (info.Sha256Url is not null)
            {
                var expected = ReleaseParser.ParseSha256(await Http.GetStringAsync(info.Sha256Url, ct).ConfigureAwait(false));
                if (expected is null) throw new InvalidDataException("Prüfsumme konnte nicht gelesen werden.");
                string actual;
                await using (var fs = File.OpenRead(staged))
                    actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false)).ToLowerInvariant();
                if (actual != expected) throw new InvalidDataException("Die Prüfsumme der Update-Datei stimmt nicht.");
            }

            var exe = AppPaths.ExePath;
            var old = exe + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try
            {
                File.Move(staged, exe);
            }
            catch
            {
                File.Move(old, exe); // zurückrollen
                throw;
            }
            Installed = true;
            InstalledVersionText = info.Tag;
            Log.Info("Update " + info.Tag + " installiert.");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Update konnte nicht installiert werden.", ex);
            try { if (File.Exists(staged)) File.Delete(staged); } catch { }
            return false;
        }
    }

    /// <summary>Startet die (neue) EXE und lässt diese auf das Ende dieses Prozesses warten.</summary>
    public static void RestartApp()
    {
        try
        {
            var psi = new ProcessStartInfo(AppPaths.ExePath) { UseShellExecute = false, WorkingDirectory = AppPaths.AppDirectory };
            psi.ArgumentList.Add("--wait-pid");
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            Process.Start(psi);
        }
        catch (Exception ex) { Log.Error("Neustart fehlgeschlagen.", ex); }
    }
}
