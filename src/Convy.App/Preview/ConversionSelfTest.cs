using System.Diagnostics;
using System.IO;
using System.Text;
using Convy.App.Services;
using Convy.Core;

namespace Convy.App.Preview;

/// <summary>Echter End-to-End-Test: erzeugt Testmedien und wandelt jedes Format in jedem Profil wirklich um.</summary>
internal static class ConversionSelfTest
{
    public static int Run(string ffmpegDir, string reportPath)
    {
        var report = new StringBuilder();
        var failures = 0;
        var total = 0;
        try
        {
            var ffmpeg = Path.Combine(ffmpegDir, "ffmpeg.exe");
            var ffprobe = Path.Combine(ffmpegDir, "ffprobe.exe");
            if (!File.Exists(ffmpeg)) throw new FileNotFoundException("ffmpeg.exe nicht gefunden: " + ffmpeg);

            var work = Path.Combine(Path.GetTempPath(), "convy-e2e-" + Guid.NewGuid().ToString("N")[..8]);
            var src = Path.Combine(work, "Quelle mit Ümlaut");
            var outDir = Path.Combine(work, "out");
            Directory.CreateDirectory(src);
            Directory.CreateDirectory(outDir);

            var video = Path.Combine(src, "Bügelperlen Test.mp4");
            var audio = Path.Combine(src, "Lied Test.mp3");
            var image = Path.Combine(src, "Bild Test.png");
            Exec(ffmpeg, "-loglevel", "error", "-y", "-f", "lavfi", "-i", "testsrc2=d=3:s=1280x720:r=25", "-f", "lavfi", "-i", "sine=f=440:d=3",
                "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest", video);
            Exec(ffmpeg, "-loglevel", "error", "-y", "-f", "lavfi", "-i", "sine=f=440:d=3", "-c:a", "libmp3lame", audio);
            Exec(ffmpeg, "-loglevel", "error", "-y", "-f", "lavfi", "-i", "testsrc2=s=2000x1500", "-frames:v", "1", image);
            report.AppendLine($"Testmedien: Video {new FileInfo(video).Length} B, Audio {new FileInfo(audio).Length} B, Bild {new FileInfo(image).Length} B");

            var service = new ConversionService(work, work, () => ffmpegDir);
            var tools = service.LocateFfmpeg();
            report.AppendLine("Verwendetes FFmpeg: " + tools?.Ffmpeg);

            total++;
            try
            {
                var preview = service.ExtractPreviewAsync(video, 1.5, CancellationToken.None).GetAwaiter().GetResult();
                if (preview is null || new FileInfo(preview).Length == 0) throw new InvalidOperationException("kein Vorschaubild");
                report.AppendLine($"OK     Vorschaubild für Bildauswahl: {new FileInfo(preview).Length} B");
                File.Delete(preview);
            }
            catch (Exception ex) { failures++; report.AppendLine("FEHLER Vorschaubild: " + ex.Message); }

            foreach (var (path, family) in new[] { (video, MediaFamily.Video), (audio, MediaFamily.Audio), (image, MediaFamily.Image) })
            {
                foreach (var category in FileClassifier.CategoriesFor(family))
                {
                    foreach (var format in ConversionCatalog.FormatsFor(family, category))
                    {
                        foreach (var profile in format.Profiles)
                        {
                            total++;
                            var name = $"{Path.GetFileNameWithoutExtension(path)}_{category}-{format.Id}-{profile.Id}{format.Extension}";
                            var dest = Path.Combine(outDir, name);
                            var label = $"{family}->{category}/{format.Id}/{profile.Id}";
                            try
                            {
                                var plan = new ConversionPlan(path, family, category, format, profile, dest);
                                var status = service.ConvertAsync(plan, new Progress<ConversionProgress>(), CancellationToken.None).GetAwaiter().GetResult();
                                var len = File.Exists(dest) ? new FileInfo(dest).Length : 0;
                                if (len == 0) throw new InvalidOperationException("Ausgabedatei fehlt oder ist leer.");
                                if (File.Exists(ffprobe) && Exec(ffprobe, "-v", "error", dest) != 0)
                                    throw new InvalidOperationException("Ausgabe ist nicht lesbar (ffprobe).");
                                report.AppendLine($"OK     {label}: {len} B ({status})");
                            }
                            catch (Exception ex)
                            {
                                failures++;
                                report.AppendLine($"FEHLER {label}: {ex.Message}");
                            }
                        }
                    }
                }
            }
            try { Directory.Delete(work, true); } catch { }
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine("Test abgebrochen: " + ex);
        }
        report.AppendLine($"Ergebnis: {total - failures}/{total} Umwandlungen erfolgreich, {failures} Fehler.");
        File.WriteAllText(reportPath, report.ToString());
        return failures == 0 && total > 0 ? 0 : 3;
    }

    static int Exec(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        p.WaitForExit();
        if (p.ExitCode != 0 && Path.GetFileNameWithoutExtension(exe) == "ffmpeg") throw new InvalidOperationException("ffmpeg: " + e.Result);
        return p.ExitCode;
    }
}
