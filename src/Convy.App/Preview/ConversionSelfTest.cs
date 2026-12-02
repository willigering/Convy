using System.Diagnostics;
using System.IO;
using System.Text;
using Convy.App.Services;
using Convy.Core;

namespace Convy.App.Preview;

/// <summary>Echter End-to-End-Test: erzeugt Testmedien und wandelt jedes Format in jedem Profil wirklich um.</summary>
internal static class ConversionSelfTest
{
    public static int Run(string ffmpegDir, string reportPath, string? popplerDir = null)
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
            if (!string.IsNullOrWhiteSpace(popplerDir) && File.Exists(Path.Combine(popplerDir, "pdftoppm.exe")))
            {
                service.UsePopplerFrom(popplerDir);
                var pdf = Path.Combine(src, "Dokument Test.pdf");
                File.WriteAllBytes(pdf, MakeTextPdf());
                foreach (var category in FileClassifier.CategoriesFor(MediaFamily.Pdf))
                {
                    foreach (var format in ConversionCatalog.FormatsFor(MediaFamily.Pdf, category))
                    {
                        foreach (var profile in format.Profiles)
                        {
                            total++;
                            var dest = Path.Combine(outDir, $"pdf_{category}-{format.Id}-{profile.Id}{format.Extension}");
                            var label = $"Pdf->{category}/{format.Id}/{profile.Id}";
                            try
                            {
                                var plan = new ConversionPlan(pdf, MediaFamily.Pdf, category, format, profile, dest);
                                var status = service.ConvertAsync(plan, new Progress<ConversionProgress>(), CancellationToken.None).GetAwaiter().GetResult();
                                var ok = File.Exists(dest) && new FileInfo(dest).Length > 0;
                                if (!ok && category == CategoryKind.Image) ok = File.Exists(Path.Combine(outDir, Path.GetFileNameWithoutExtension(dest) + format.Extension));
                                // pdf->pdf kann bei winziger Quelle "bereits kleiner" melden – das ist ein gewollter, klarer Hinweis
                                if (!ok) throw new InvalidOperationException("Ausgabedatei fehlt oder ist leer.");
                                report.AppendLine($"OK     {label}: {status}");
                            }
                            catch (InvalidOperationException ex) when (format.Id == "pdf" && ex.Message.Contains("bereits kleiner"))
                            {
                                report.AppendLine($"OK     {label}: {ex.Message}");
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
            else report.AppendLine("PDF-Test übersprungen (kein Poppler-Ordner angegeben).");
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

    /// <summary>Minimales, gültiges PDF mit einer Seite und zwei Textzeilen (Helvetica).</summary>
    static byte[] MakeTextPdf()
    {
        var content = "BT /F1 18 Tf 72 720 Td (Hallo Convy, dies ist ein Test.) Tj 0 -28 Td (Zweite Zeile im selben Absatz.) Tj ET";
        var objs = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        };
        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objs.Length; i++)
        {
            offsets.Add(sb.Length);
            sb.Append($"{i + 1} 0 obj\n{objs[i]}\nendobj\n");
        }
        var xref = sb.Length;
        sb.Append($"xref\n0 {objs.Length + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append($"{o:D10} 00000 n \n");
        sb.Append($"trailer\n<< /Size {objs.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(sb.ToString());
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
