using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using Convy.App.Infrastructure;

namespace Convy.App.Services;

/// <summary>Lädt auf Wunsch Poppler (pdftoppm, pdftotext) für Windows in den Convy-Datenordner.</summary>
internal static class PopplerDownloader
{
    const string ApiUrl = "https://api.github.com/repos/oschwartz10612/poppler-windows/releases/latest";

    public static string TargetDirectory => Path.Combine(AppPaths.DataDirectory, "poppler");

    public static async Task DownloadAsync(IProgress<double> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(TargetDirectory);
        var zip = Path.Combine(Path.GetTempPath(), "convy-poppler-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Convy-Updater");
            var json = await http.GetStringAsync(ApiUrl, ct).ConfigureAwait(false);
            string? url = null;
            using (var doc = JsonDocument.Parse(json))
            {
                foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString() ?? "";
                    if (name.StartsWith("Release-", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        url = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }
            if (url is null) throw new InvalidDataException("Kein Poppler-Paket für Windows gefunden.");

            using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? 0;
                await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var dst = File.Create(zip);
                var buffer = new byte[81920];
                long read = 0;
                int n;
                while ((n = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                    read += n;
                    if (total > 0) progress.Report(0.9 * read / total);
                }
            }

            ExtractBin(zip, TargetDirectory);
            if (!File.Exists(Path.Combine(TargetDirectory, "pdftoppm.exe")))
                throw new InvalidDataException("Im Download wurde kein pdftoppm.exe gefunden.");
            progress.Report(1);
            Log.Info("Poppler heruntergeladen nach " + TargetDirectory);
        }
        finally
        {
            try { if (File.Exists(zip)) File.Delete(zip); } catch { }
        }
    }

    /// <summary>Entpackt alle Dateien aus ".../Library/bin/" flach in den Zielordner.</summary>
    public static void ExtractBin(string zipPath, string target)
    {
        Directory.CreateDirectory(target);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (entry.Name.Length == 0) continue;
            var full = entry.FullName.Replace('\\', '/');
            if (!full.Contains("/bin/", StringComparison.OrdinalIgnoreCase)) continue;
            var ext = Path.GetExtension(entry.Name).ToLowerInvariant();
            if (ext is not (".exe" or ".dll")) continue;
            entry.ExtractToFile(Path.Combine(target, entry.Name), overwrite: true);
        }
    }
}
