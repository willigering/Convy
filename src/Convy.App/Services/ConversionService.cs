using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Convy.App.Infrastructure;
using Convy.Core;

namespace Convy.App.Services;

internal sealed class ConversionProgress
{
    public double? Fraction { get; init; }
    public string Status { get; init; } = "";
    public long? BytesWritten { get; init; }
    public bool Finished { get; init; }
    public bool Failed { get; init; }
    public string? Error { get; init; }
}

internal sealed class ConversionService
{
    readonly string _appDirectory;
    readonly string _dataDirectory;
    readonly Func<string?> _configuredFfmpeg;

    public ConversionService(string appDirectory, string dataDirectory, Func<string?> configuredFfmpeg)
    {
        _appDirectory = appDirectory;
        _dataDirectory = dataDirectory;
        _configuredFfmpeg = configuredFfmpeg;
    }

    public FfmpegPaths? LocateFfmpeg()
    {
        // Das von Convy selbst geladene FFmpeg hat Vorrang vor irgendeiner (evtl. alten) Version im PATH.
        var own = Path.Combine(_dataDirectory, "ffmpeg", FfmpegLocator.Exe("ffmpeg"));
        if (string.IsNullOrWhiteSpace(_configuredFfmpeg()) && File.Exists(own))
        {
            var ownTools = FfmpegLocator.Locate(own, null, null);
            if (ownTools is not null) return ownTools;
        }
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FfmpegLocator.Locate(_configuredFfmpeg(), _appDirectory, local)
            ?? FfmpegLocator.Locate(null, Path.Combine(_dataDirectory, "ffmpeg"), null);
    }

    /// <summary>Holt ein verkleinertes Vorschaubild an der gewünschten Stelle (für die Bildauswahl).</summary>
    public async Task<string?> ExtractPreviewAsync(string path, double seconds, CancellationToken ct)
    {
        var tools = LocateFfmpeg();
        if (tools is null) return null;
        var tmp = Path.Combine(Path.GetTempPath(), "convy-vorschau-" + Guid.NewGuid().ToString("N") + ".jpg");
        var psi = new ProcessStartInfo
        {
            FileName = tools.Ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var a in new[] { "-hide_banner", "-loglevel", "error", "-y", "-ss", seconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                     "-i", path, "-frames:v", "1", "-an", "-vf", "scale='min(960,iw)':-2", "-q:v", "4", tmp })
            psi.ArgumentList.Add(a);
        try
        {
            using var proc = Process.Start(psi);
            if (proc is null) return null;
            proc.PriorityClass = ProcessPriorityClass.BelowNormal;
            var o = proc.StandardOutput.ReadToEndAsync();
            var e = proc.StandardError.ReadToEndAsync();
            using (ct.Register(() => { try { proc.Kill(); } catch { } }))
                await proc.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            if (ct.IsCancellationRequested) { TryDelete(tmp); return null; }
            return proc.ExitCode == 0 && File.Exists(tmp) ? tmp : null;
        }
        catch (Exception ex) { Log.Error("Vorschaubild fehlgeschlagen.", ex); return null; }
    }

    public MediaInfo? Probe(string path)
    {
        var family = FileClassifier.Classify(path);
        if (family == MediaFamily.Pdf) return new MediaInfo { FileSize = TryLength(path) };
        if (family == MediaFamily.Image)
        {
            try { return ImageConversion.Probe(path); }
            catch (Exception ex)
            {
                Log.Error("Bild konnte nicht gelesen werden: " + path, ex);
                return new MediaInfo { FileSize = TryLength(path) };
            }
        }
        var tools = LocateFfmpeg();
        if (tools?.Ffprobe is null) return new MediaInfo { FileSize = TryLength(path), HasVideo = family == MediaFamily.Video, HasAudio = family is MediaFamily.Audio or MediaFamily.Video };
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = tools.Ffprobe,
                ArgumentList = { "-v", "quiet", "-print_format", "json", "-show_format", "-show_streams", path },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using var proc = Process.Start(psi);
            if (proc is null) return null;
            var stdout = proc.StandardOutput.ReadToEndAsync();
            var stderr = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(15_000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                Log.Error("ffprobe-Zeitlimit erreicht: " + path);
                return new MediaInfo { FileSize = TryLength(path) };
            }
            var json = stdout.GetAwaiter().GetResult();
            _ = stderr.GetAwaiter().GetResult();
            if (proc.ExitCode != 0 || string.IsNullOrWhiteSpace(json)) return new MediaInfo { FileSize = TryLength(path) };
            var info = FfprobeJsonParser.Parse(json, TryLength(path));
            return info;
        }
        catch (Exception ex)
        {
            Log.Error("ffprobe ist fehlgeschlagen: " + path, ex);
            return new MediaInfo { FileSize = TryLength(path) };
        }
    }

    public bool NeedsFfmpeg(ConversionPlan plan)
        => plan.SourceFamily != MediaFamily.Pdf && (plan.SourceFamily != MediaFamily.Image || plan.Category != CategoryKind.Image);

    public bool NeedsPoppler(ConversionPlan plan) => plan.SourceFamily == MediaFamily.Pdf;

    /// <summary>Sucht pdftoppm/pdftotext: zuerst im Convy-Datenordner, dann neben der EXE, zuletzt im PATH.</summary>
    public string? LocatePopplerDirectory()
    {
        foreach (var dir in new[] { Path.Combine(_dataDirectory, "poppler"), Path.Combine(_appDirectory, "poppler"), _popplerOverride })
        {
            if (!string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "pdftoppm.exe")) && File.Exists(Path.Combine(dir, "pdftotext.exe")))
                return dir;
        }
        return null;
    }

    string? _popplerOverride;
    public void UsePopplerFrom(string directory) => _popplerOverride = directory;

    public async Task<string> ConvertAsync(ConversionPlan plan, IProgress<ConversionProgress> progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(plan.OutputPath) ?? ".");
        if (plan.SourceFamily == MediaFamily.Image && plan.Category == CategoryKind.Image)
        {
            return await ConvertImageAsync(plan, progress, cancellationToken).ConfigureAwait(false);
        }

        if (plan.SourceFamily == MediaFamily.Pdf)
            return await ConvertPdfAsync(plan, progress, cancellationToken).ConfigureAwait(false);

        var tools = LocateFfmpeg() ?? throw new InvalidOperationException("FFmpeg wurde nicht gefunden.");
        var info = await Task.Run(() => Probe(plan.SourcePath), cancellationToken).ConfigureAwait(false);
        if (plan.Format.Id == "gif" && plan.Profile.Settings.GifMaxSourceRatio is double ratio && info is { FileSize: > 0 })
            return await ConvertGifWithinBudgetAsync(plan, tools, info, ratio, progress, cancellationToken).ConfigureAwait(false);
        return await RunFfmpegAsync(plan, tools, info, null, null, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>GIF wird so lange mit weniger Auflösung/Bildrate neu erzeugt, bis es im Größenbudget zum Video liegt.</summary>
    async Task<string> ConvertGifWithinBudgetAsync(ConversionPlan plan, FfmpegPaths tools, MediaInfo info, double ratio, IProgress<ConversionProgress> progress, CancellationToken ct)
    {
        var limit = (long)(info.FileSize * ratio);
        var s = plan.Profile.Settings;
        var height = Math.Min(s.MaxHeight ?? 720, info.Height ?? int.MaxValue);
        double fps = Math.Min(s.Fps ?? 15, info.Fps ?? 30);
        string status = "";
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            status = await RunFfmpegAsync(plan, tools, info, height, (int)Math.Round(fps), progress, ct).ConfigureAwait(false);
            var size = new FileInfo(plan.OutputPath).Length;
            Log.Info($"GIF Versuch {attempt}: {size} Bytes bei {height}p/{fps:0} fps (Ziel höchstens {limit}).");
            if (size <= limit || (height <= 160 && fps <= 5)) break;
            // Größe wächst etwa mit Höhe² × Bildrate: beides gleichmäßig senken.
            var k = Math.Pow(limit / (double)size * 0.9, 1.0 / 3.0);
            height = Math.Max(160, (int)(height * k) / 2 * 2);
            fps = Math.Max(5, fps * k);
        }
        var final = new FileInfo(plan.OutputPath).Length;
        return $"Fertig – {SizeFormatter.FormatBytes(final)} ({final * 100.0 / Math.Max(1, info.FileSize):0} % des Videos)";
    }

    async Task<string> RunFfmpegAsync(ConversionPlan plan, FfmpegPaths tools, MediaInfo? info, int? gifHeight, int? gifFps, IProgress<ConversionProgress> progress, CancellationToken cancellationToken)
    {
        var job = FfmpegArgumentBuilder.Build(plan.SourcePath, plan.OutputPath, plan.Profile, plan.Format, info, plan.FrameAtSeconds, gifHeight, gifFps);
        var parser = new FfmpegProgressParser(info?.Duration);

        var psi = new ProcessStartInfo
        {
            FileName = tools.Ffmpeg,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in job.Arguments) psi.ArgumentList.Add(arg);
        Log.Info("FFmpeg: " + tools.Ffmpeg + (File.Exists(tools.Ffmpeg) ? " (" + new FileInfo(tools.Ffmpeg).Length / 1024 / 1024 + " MB)" : ""));

        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var stderr = new StringBuilder();
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (stderr) stderr.AppendLine(e.Data);
        };

        if (!proc.Start()) throw new InvalidOperationException("FFmpeg konnte nicht gestartet werden.");
        try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        proc.BeginErrorReadLine();

        var stdoutTask = Task.Run(async () =>
        {
            var buffer = new char[1024];
            while (true)
            {
                var n = await proc.StandardOutput.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                if (n <= 0) break;
                parser.Feed(new string(buffer, 0, n));
                progress.Report(new ConversionProgress
                {
                    Fraction = parser.Fraction,
                    BytesWritten = parser.TotalSize,
                    Status = parser.Fraction is double f
                        ? $"{f * 100:0} %"
                        : "Umwandlung läuft …"
                });
            }
            parser.Flush();
        }, cancellationToken);

        try
        {
            await using var reg = cancellationToken.Register(() =>
            {
                try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
            });
            await Task.WhenAll(stdoutTask, proc.WaitForExitAsync(cancellationToken)).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryDelete(plan.OutputPath);
            throw;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            TryDelete(plan.OutputPath);
            throw new OperationCanceledException();
        }

        if (proc.ExitCode != 0 || !File.Exists(plan.OutputPath))
        {
            TryDelete(plan.OutputPath);
            var err = TrimError(stderr.ToString());
            Log.Error("ffmpeg endete mit Code " + proc.ExitCode + ". " + err + " | Argumente: " + string.Join(" ", job.Arguments.Select(a => "\"" + a + "\"")));
            lock (stderr) Log.Error("ffmpeg-Ausgabe: " + stderr.ToString().Replace("\r", "").Replace("\n", " ¶ "));
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(err)
                ? "Die Umwandlung ist fehlgeschlagen."
                : "Die Umwandlung ist fehlgeschlagen. " + err);
        }

        var length = new FileInfo(plan.OutputPath).Length;
        var doneText = "Fertig – " + SizeFormatter.FormatBytes(length);
        progress.Report(new ConversionProgress
        {
            Fraction = 1,
            Finished = true,
            BytesWritten = length,
            Status = doneText
        });
        return doneText;
    }

    async Task<string> ConvertPdfAsync(ConversionPlan plan, IProgress<ConversionProgress> progress, CancellationToken ct)
    {
        var dir = LocatePopplerDirectory() ?? throw new InvalidOperationException("Das PDF-Werkzeug (Poppler) fehlt.");
        var toppm = Path.Combine(dir, "pdftoppm.exe");
        var totext = Path.Combine(dir, "pdftotext.exe");
        var s = plan.Profile.Settings;
        var work = Path.Combine(Path.GetTempPath(), "convy-pdf-" + Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(work);
        progress.Report(new ConversionProgress { Status = "PDF wird umgewandelt …", Fraction = 0.1 });
        try
        {
            var id = plan.Format.Id;
            if (plan.Category == CategoryKind.Image)
            {
                var jpeg = id == "jpg";
                var args = new List<string> { "-r", (s.PdfDpi ?? 150).ToString() };
                if (jpeg) args.AddRange(["-jpeg", "-jpegopt", "quality=" + (s.ImageQuality ?? 85)]); else args.Add("-png");
                args.AddRange([plan.SourcePath, Path.Combine(work, "Seite")]);
                await RunToolAsync(toppm, args, ct).ConfigureAwait(false);
                var files = Directory.GetFiles(work).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                if (files.Count == 0) throw new InvalidOperationException("Aus dem PDF konnten keine Seiten erzeugt werden.");
                if (files.Count == 1)
                {
                    File.Move(files[0], plan.OutputPath, overwrite: true);
                    return Finish(plan, progress, "Fertig – 1 Seite, " + SizeFormatter.FormatBytes(new FileInfo(plan.OutputPath).Length));
                }
                var folder = UniqueFolder(Path.ChangeExtension(plan.OutputPath, null));
                Directory.CreateDirectory(folder);
                long total = 0;
                for (var i = 0; i < files.Count; i++)
                {
                    var dest = Path.Combine(folder, $"Seite {i + 1}{plan.Format.Extension}");
                    File.Move(files[i], dest);
                    total += new FileInfo(dest).Length;
                }
                return Finish(plan, progress, $"Fertig – {files.Count} Seiten im Ordner \"{Path.GetFileName(folder)}\" ({SizeFormatter.FormatBytes(total)})");
            }

            if (id == "pdf")
            {
                await RunToolAsync(toppm, ["-r", (s.PdfDpi ?? 130).ToString(), "-jpeg", "-jpegopt", "quality=" + (s.ImageQuality ?? 75), plan.SourcePath, Path.Combine(work, "Seite")], ct).ConfigureAwait(false);
                var pages = Directory.GetFiles(work, "*.jpg").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Select(File.ReadAllBytes).ToList();
                if (pages.Count == 0) throw new InvalidOperationException("Aus dem PDF konnten keine Seiten erzeugt werden.");
                await Task.Run(() => DocumentWriters.WriteImagePdf(plan.OutputPath, pages, s.PdfDpi ?? 130), ct).ConfigureAwait(false);
                var before = TryLength(plan.SourcePath);
                var after = new FileInfo(plan.OutputPath).Length;
                if (after >= before)
                {
                    TryDelete(plan.OutputPath);
                    throw new InvalidOperationException($"Das PDF ({SizeFormatter.FormatBytes(before)}) ist bereits kleiner, als es als Bilderfolge würde ({SizeFormatter.FormatBytes(after)}). Probiere „Kleine Datei“.");
                }
                return Finish(plan, progress, $"Fertig – {SizeFormatter.FormatBytes(after)} (Original {SizeFormatter.FormatBytes(before)}, {(1 - after / (double)before) * 100:0} % gespart; Text nicht mehr markierbar)");
            }

            var txt = Path.Combine(work, "text.txt");
            await RunToolAsync(totext, ["-enc", "UTF-8", "-nopgbrk", plan.SourcePath, txt], ct).ConfigureAwait(false);
            var raw = File.Exists(txt) ? await File.ReadAllTextAsync(txt, Encoding.UTF8, ct).ConfigureAwait(false) : "";
            if (string.IsNullOrWhiteSpace(raw))
                throw new InvalidOperationException("Im PDF steckt kein auswählbarer Text, vermutlich ist es ein Scan. Texterkennung (OCR) ist noch nicht eingebaut – nutze stattdessen „Bild“.");
            var paragraphs = DocumentWriters.Paragraphs(raw);
            var title = Path.GetFileNameWithoutExtension(plan.SourcePath);
            switch (id)
            {
                case "txt": await File.WriteAllTextAsync(plan.OutputPath, raw, new UTF8Encoding(true), ct).ConfigureAwait(false); break;
                case "html": await File.WriteAllTextAsync(plan.OutputPath, DocumentWriters.ToHtml(title, paragraphs), new UTF8Encoding(false), ct).ConfigureAwait(false); break;
                case "docx": DocumentWriters.WriteDocx(plan.OutputPath, paragraphs); break;
                default: throw new InvalidOperationException("Unbekanntes Zielformat: " + id);
            }
            return Finish(plan, progress, $"Fertig – {paragraphs.Count} Absätze, {SizeFormatter.FormatBytes(new FileInfo(plan.OutputPath).Length)} (nur Text, ohne Layout)");
        }
        catch (OperationCanceledException) { TryDelete(plan.OutputPath); throw; }
        finally { try { Directory.Delete(work, true); } catch { } }
    }

    static string Finish(ConversionPlan plan, IProgress<ConversionProgress> progress, string status)
    {
        Log.Info($"PDF umgewandelt: {plan.Format.Id}/{plan.Profile.Id} – {status}");
        progress.Report(new ConversionProgress { Fraction = 1, Finished = true, Status = status });
        return status;
    }

    static string UniqueFolder(string path)
    {
        if (!Directory.Exists(path)) return path;
        for (var i = 2; ; i++)
        {
            var candidate = $"{path} ({i})";
            if (!Directory.Exists(candidate)) return candidate;
        }
    }

    static async Task RunToolAsync(string exe, IEnumerable<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Werkzeug konnte nicht gestartet werden.");
        try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        var err = proc.StandardError.ReadToEndAsync();
        var outp = proc.StandardOutput.ReadToEndAsync();
        await using var reg = ct.Register(() => { try { proc.Kill(true); } catch { } });
        await proc.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (proc.ExitCode != 0)
        {
            var text = (await err.ConfigureAwait(false)).Trim();
            Log.Error($"{Path.GetFileName(exe)} endete mit Code {proc.ExitCode}: {text}");
            throw new InvalidOperationException(text.Contains("password", StringComparison.OrdinalIgnoreCase)
                ? "Das PDF ist passwortgeschützt."
                : "Das PDF konnte nicht gelesen werden. " + text);
        }
    }

    async Task<string> ConvertImageAsync(ConversionPlan plan, IProgress<ConversionProgress> progress, CancellationToken cancellationToken)
    {
        progress.Report(new ConversionProgress { Status = "Bild wird umgewandelt …", Fraction = 0.1 });
        var result = await Task.Run(() => ImageConversion.Convert(plan.SourcePath, plan.OutputPath, plan.Profile, cancellationToken), cancellationToken).ConfigureAwait(false);
        if (!File.Exists(plan.OutputPath)) throw new InvalidOperationException("Die Bilddatei konnte nicht geschrieben werden.");
        var length = new FileInfo(plan.OutputPath).Length;
        var status = "Fertig – " + SizeFormatter.FormatBytes(length);
        if (plan.Profile.Settings.SmartShrink)
        {
            status += result.Smaller
                ? $" (Original {SizeFormatter.FormatBytes(result.SourceBytes)}, {result.SavedFraction * 100:0} % gespart)"
                : $" – das Original ({SizeFormatter.FormatBytes(result.SourceBytes)}) war schon sehr klein, mehr geht ohne sichtbaren Verlust nicht";
        }
        Log.Info($"Bild umgewandelt: {result.SourceBytes} → {length} Bytes ({plan.Format.Id}/{plan.Profile.Id})");
        progress.Report(new ConversionProgress
        {
            Fraction = 1,
            Finished = true,
            BytesWritten = length,
            Status = status
        });
        return status;
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) { Log.Error("Unvollständige Ausgabedatei konnte nicht gelöscht werden: " + path, ex); }
    }

    static long TryLength(string path)
    {
        try { return new FileInfo(path).Length; }
        catch { return 0; }
    }

    static string TrimError(string stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr)) return string.Empty;
        var lines = stderr.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith("ffmpeg version", StringComparison.OrdinalIgnoreCase)
                        && !l.StartsWith("  built with", StringComparison.OrdinalIgnoreCase)
                        && !l.StartsWith("  configuration:", StringComparison.OrdinalIgnoreCase)
                        && !l.StartsWith("  lib", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var last = lines.LastOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)) ?? lines.LastOrDefault();
        if (last is null) return string.Empty;
        return last.Length > 180 ? last[..180] + "…" : last;
    }
}
