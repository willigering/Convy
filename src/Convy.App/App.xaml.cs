using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Convy.App.Infrastructure;
using Convy.App.Native;
using Convy.App.Preview;
using Convy.App.Services;
using Convy.App.Views;
using Convy.Core;
using Microsoft.Win32;

namespace Convy.App;

public partial class App : Application
{
    public static string Version { get; } =
        typeof(App).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.2.0";

    Mutex? _mutex;
    UpdateService _updates = null!;
    DispatcherTimer? _updateTimer;
    int _locating;
    long _locatingSince;
    bool _updateBusy;
    MouseHoldHook? _hook;
    TrayService? _tray;
    AppSettings _settings = new();
    ConversionService _conversion = null!;
    RadialMenuWindow? _menu;
    SettingsWindow? _settingsWindow;
    bool _paused;

    protected override void OnStartup(StartupEventArgs e)
    {
        try { StartupCore(e); }
        catch (Exception ex)
        {
            Log.Error("Start fehlgeschlagen.", ex);
            try { System.Windows.MessageBox.Show("Convy konnte nicht starten:\n\n" + ex.Message + "\n\nDetails: " + Path.Combine(AppPaths.DataDirectory, "convy.log"), "Convy", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
            Shutdown();
        }
    }

    void StartupCore(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, ev) =>
        {
            Log.Error("Unbehandelte Ausnahme.", ev.Exception);
            ev.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log.Error("Schwerer Fehler.", ev.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ev) => { Log.Error("Aufgabenfehler.", ev.Exception); ev.SetObserved(); };

        var args = e.Args;
        Log.Init(AppPaths.DataDirectory);
        Log.Info($"Start {Version} von {AppPaths.ExePath}");
        WaitForPreviousInstance(args);
        UpdateService.CleanupOld();
        var firstRun = !SettingsStore.Exists(AppPaths.DataDirectory);
        _settings = SettingsStore.Load(AppPaths.DataDirectory);
        var preview = HasFlag(args, "--screenshot") || HasFlag(args, "--preview") || HasFlag(args, "--selbsttest") || HasFlag(args, "--selftest");
        if (firstRun && !preview)
        {
            // Erster Start: mit Windows starten ist standardmäßig an.
            _settings.Autostart = true;
            Autostart.Set(true, AppPaths.ExePath);
            try { SettingsStore.Save(AppPaths.DataDirectory, _settings); } catch (Exception ex) { Log.Error("Einstellungen konnten nicht gespeichert werden.", ex); }
        }
        else
        {
            _settings.Autostart = Autostart.IsEnabled();
            if (_settings.Autostart && !preview) Autostart.Set(true, AppPaths.ExePath); // Pfad nachziehen, falls die EXE verschoben wurde
        }
        _paused = _settings.Paused;
        _updates = new UpdateService(System.Version.TryParse(Version, out var cur) ? cur : new System.Version(0, 2, 0));
        _conversion = new ConversionService(AppPaths.AppDirectory, AppPaths.DataDirectory, () => _settings.FfmpegPath);

        if (HasFlag(args, "--screenshot") || HasFlag(args, "--preview"))
        {
            var dir = ArgValue(args, "--screenshot") ?? ArgValue(args, "--out") ?? Path.Combine(AppPaths.AppDirectory, "screenshots");
            if (HasFlag(args, "--screenshot") && string.IsNullOrWhiteSpace(ArgValue(args, "--screenshot")))
            {
                // --screenshot ohne Pfad: Standardordner
            }
            try
            {
                ScreenshotRunner.Run(dir, stayOpen: HasFlag(args, "--preview") && !HasFlag(args, "--screenshot"));
            }
            catch (Exception ex)
            {
                Log.Error("Vorschau/Screenshot fehlgeschlagen.", ex);
            }
            if (!HasFlag(args, "--preview") || HasFlag(args, "--screenshot"))
                Shutdown();
            return;
        }

        if (HasFlag(args, "--selbsttest") || HasFlag(args, "--selftest"))
        {
            RunSelfTest();
            Shutdown();
            return;
        }

        if (HasFlag(args, "--konvertiertest"))
        {
            var dir = ArgValue(args, "--konvertiertest") ?? "";
            Environment.ExitCode = ConversionSelfTest.Run(dir, Path.Combine(AppPaths.AppDirectory, "convy-konvertiertest.txt"), args.Length > Array.IndexOf(args, "--konvertiertest") + 2 ? args[Array.IndexOf(args, "--konvertiertest") + 2] : null);
            Shutdown();
            return;
        }

        var openPath = ArgValue(args, "--open");
        if (!EnsureSingleInstance())
        {
            if (!string.IsNullOrWhiteSpace(openPath) && ShellIntegration.SendToRunning(openPath))
            {
                Shutdown();
                return;
            }
            // Eine alte Instanz läuft noch (z. B. nach einem Update): anbieten, sie zu beenden.
            var ask = System.Windows.MessageBox.Show("Convy läuft bereits im Hintergrund, reagiert aber evtl. nicht mehr.\n\nAlte Instanz beenden und neu starten?", "Convy", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes || !ReplaceOldInstances() || !EnsureSingleInstance())
            {
                Shutdown();
                return;
            }
        }

        _tray = new TrayService
        {
            CheckUpdates = () => _ = CheckForUpdatesAsync(manual: true),
            TestFile = StartFileTest,
            OpenSettings = ShowSettings,
            Quit = Shutdown,
            IsPaused = () => _paused,
            TogglePause = TogglePause
        };
        _tray.Show();
        _tray.RefreshPauseText();

        _hook = new MouseHoldHook
        {
            HoldMilliseconds = _settings.HoldMilliseconds,
            Paused = _paused,
            IsPointOnMenu = (x, y) => _menu is { IsVisible: true } && _menu.HitTestPhysical(x, y)
        };
        _hook.HoldReached += OnHoldReached;
        _hook.EscapePressed += CloseMenu;
        _hook.ClickOutside += CloseMenu;
        _hook.MenuClick += (x, y) =>
        {
            if (_menu is { IsVisible: true } menu) menu.ClickPhysical(x, y);
        };
        _hook.Start();
        Log.Info($"Convy {Version} gestartet. Haltezeit={_settings.HoldMilliseconds} ms portable={AppPaths.IsPortable} Hook={_hook.IsRunning} Windows={Environment.OSVersion.Version}");
        if (!_hook.IsRunning)
            _tray.Notify("Convy", "Die Maus-Überwachung konnte nicht gestartet werden. Details stehen in convy.log.");

        ShellIntegration.Register(AppPaths.ExePath);
        ShellIntegration.Listen(path => Dispatcher.BeginInvoke(() => OpenFromShell(path)));
        if (!string.IsNullOrWhiteSpace(openPath)) Dispatcher.BeginInvoke(() => OpenFromShell(openPath));

        StartUpdateChecks();

        if (HasFlag(args, "--test-file"))
        {
            var path = ArgValue(args, "--test-file");
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                Dispatcher.BeginInvoke(() => OpenMenuForFile(path, centered: true));
        }
    }

    static void WaitForPreviousInstance(string[] args)
    {
        var value = ArgValue(args, "--wait-pid");
        if (!int.TryParse(value, out var pid)) return;
        try
        {
            using var old = Process.GetProcessById(pid);
            old.WaitForExit(20_000);
        }
        catch (ArgumentException) { /* Prozess ist bereits beendet */ }
        catch (Exception ex) { Log.Error("Warten auf alte Instanz fehlgeschlagen.", ex); }
    }

    bool EnsureSingleInstance()
    {
        _mutex = new Mutex(true, @"Local\GeringDigital.Convy", out var created);
        if (created) return true;
        Log.Info("Convy läuft bereits – zweite Instanz wird beendet.");
        return false;
    }

    static bool ReplaceOldInstances()
    {
        try
        {
            var me = Environment.ProcessId;
            foreach (var p in Process.GetProcessesByName("Convy"))
            {
                using (p)
                {
                    if (p.Id == me) continue;
                    try { p.Kill(); p.WaitForExit(5000); } catch (Exception ex) { Log.Error("Alte Instanz nicht beendbar.", ex); }
                }
            }
            Thread.Sleep(300);
            return true;
        }
        catch (Exception ex) { Log.Error("Alte Instanzen konnten nicht beendet werden.", ex); return false; }
    }

    void TogglePause()
    {
        _paused = !_paused;
        _settings.Paused = _paused;
        SettingsStore.Save(AppPaths.DataDirectory, _settings);
        if (_hook is not null) _hook.Paused = _paused;
        if (_paused) CloseMenu();
        _tray?.RefreshPauseText();
    }

    /// <summary>Läuft auf einem Threadpool-Thread: die Suche nach der Datei darf die Oberfläche nicht blockieren.</summary>
    void OnHoldReached(int physicalX, int physicalY)
    {
        if (_paused) return;
        // Hängt eine frühere Suche (z. B. UI-Automation einer blockierten App), nach 5 s trotzdem neu versuchen.
        if (Interlocked.Exchange(ref _locating, 1) == 1 && Environment.TickCount64 - Interlocked.Read(ref _locatingSince) < 5000) return;
        Interlocked.Exchange(ref _locatingSince, Environment.TickCount64);
        try
        {
            var located = FileLocator.TryGetFileAt(physicalX, physicalY);
            if (located is null) return;
            if (!FileClassifier.IsSupported(located.Path))
            {
                Log.Info("Dateityp nicht unterstützt: " + located.Path);
                return;
            }
            Dispatcher.BeginInvoke(() =>
            {
                if (_paused) return;
                OpenMenuAt(located.Path, located.BoundsPhysical, located.BoundsAreExact, physicalX, physicalY);
            });
        }
        catch (Exception ex)
        {
            Log.Error("Datei-Erkennung fehlgeschlagen.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _locating, 0);
        }
    }

    void OpenMenuAt(string path, RectD boundsPhysical, bool exact, int cursorX, int cursorY)
    {
        if (!NativeMethods.TryGetWorkArea(cursorX, cursorY, out var workPhys, out var dpi))
        {
            dpi = 96;
            workPhys = new NativeMethods.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
        }
        var scale = 96.0 / dpi;
        var work = new RectD(workPhys.Left * scale, workPhys.Top * scale, (workPhys.Right - workPhys.Left) * scale, (workPhys.Bottom - workPhys.Top) * scale);
        var center = exact
            ? new RectD(boundsPhysical.X * scale, boundsPhysical.Y * scale, boundsPhysical.Width * scale, boundsPhysical.Height * scale)
            : RectD.FromCenter(cursorX * scale, cursorY * scale, 64, 80);

        OpenMenu(path, center, work, drawPlaceholder: false);
    }

    void OpenFromShell(string path)
    {
        if (!File.Exists(path)) return;
        var p = System.Windows.Forms.Cursor.Position;
        OpenMenuAt(path, default, false, p.X, p.Y);
    }

    void OpenMenuForFile(string path, bool centered)
    {
        var wa = SystemParameters.WorkArea;
        var work = new RectD(wa.Left, wa.Top, wa.Width, wa.Height);
        var center = RectD.FromCenter(work.CenterX - 80, work.CenterY, 92, 96);
        OpenMenu(path, center, work, drawPlaceholder: true);
    }

    void OpenMenu(string path, RectD center, RectD work, bool drawPlaceholder)
    {
        if (!FileClassifier.IsSupported(path))
        {
            MessageCard.Show("Nicht unterstützt", "Dieser Dateityp wird noch nicht unterstützt. Convy wandelt Video, Audio und Bilder um.");
            return;
        }
        CloseMenu();
        _menu = new RadialMenuWindow();
        _menu.ProfileChosen += OnProfileChosen;
        _menu.RequestClose += CloseMenu;
        _menu.Open(path, center, work, info: null, drawPlaceholder, Path.GetFileName(path));
        _hook?.NotifyMenuOpened();
        // Mediendaten nachladen, damit die Schätzung erscheint
        var captured = path;
        var menu = _menu;
        _ = Task.Run(() =>
        {
            try
            {
                var info = _conversion.Probe(captured);
                Dispatcher.BeginInvoke(() =>
                {
                    if (ReferenceEquals(_menu, menu) && menu is { IsVisible: true }) menu.UpdateMediaInfo(info);
                });
            }
            catch (Exception ex) { Log.Error("Mediendaten konnten nicht gelesen werden.", ex); }
        });
    }

    void CloseMenu()
    {
        if (_menu is null) return;
        _menu.RequestClose -= CloseMenu;
        _menu.ProfileChosen -= OnProfileChosen;
        _menu.CloseMenu();
        _menu.Close();
        _menu = null;
        _hook?.NotifyMenuClosed();
    }

    async void OnProfileChosen(ConversionPlan plan)
    {
        CloseMenu();
        try
        {
            if (_conversion.NeedsFfmpeg(plan) && _conversion.LocateFfmpeg() is null)
            {
                var download = MessageCard.Ask(
                    "FFmpeg fehlt",
                    "Für Video- und Audio-Umwandlungen braucht Convy FFmpeg. Soll es jetzt heruntergeladen werden (ca. 150 MB, einmalig)? Bilder funktionieren auch ohne.",
                    "Herunterladen", "Später");
                if (!download) return;
                if (!await DownloadFfmpegAsync() || _conversion.LocateFfmpeg() is null) return;
            }

            if (_conversion.NeedsPoppler(plan) && _conversion.LocatePopplerDirectory() is null)
            {
                var download = MessageCard.Ask(
                    "PDF-Werkzeug fehlt",
                    "Für PDF-Umwandlungen braucht Convy das kleine Werkzeug Poppler. Soll es jetzt heruntergeladen werden (ca. 30 MB, einmalig)?",
                    "Herunterladen", "Später");
                if (!download) return;
                if (!await DownloadToolAsync("Poppler", PopplerDownloader.DownloadAsync) || _conversion.LocatePopplerDirectory() is null) return;
            }

            if (plan.Profile.Settings.ExportFrame)
            {
                var info = await Task.Run(() => _conversion.Probe(plan.SourcePath));
                var seconds = info?.Duration?.TotalSeconds ?? 0;
                if (seconds > 0.2)
                {
                    var picker = new FramePickerWindow(_conversion, plan.SourcePath, seconds,
                        Math.Min(plan.Profile.Settings.FrameAtSeconds ?? 1, seconds / 2), "Dieses Bild speichern");
                    picker.ShowDialog();
                    if (picker.SelectedSeconds is not double chosen) return;
                    plan = plan with { FrameAtSeconds = chosen };
                }
            }

            var dest = OutputNaming.BuildPath(plan.SourcePath, plan.Format, plan.Profile, _settings);
            if (_settings.OutputMode == OutputMode.AskEachTime)
            {
                var dlg = new SaveFileDialog
                {
                    Title = "Speichern als …",
                    InitialDirectory = Path.GetDirectoryName(dest) ?? "",
                    FileName = Path.GetFileName(dest),
                    AddExtension = true,
                    DefaultExt = plan.Format.Extension.TrimStart('.'),
                    Filter = FilterFor(plan.Format),
                    OverwritePrompt = true
                };
                if (dlg.ShowDialog() != true) return;
                dest = dlg.FileName;
                if (OutputPaths.SamePath(plan.SourcePath, dest))
                    dest = OutputPaths.AvoidOverwrite(plan.SourcePath, dest);
            }

            await RunConversionAsync(plan with { OutputPath = dest });
        }
        catch (Exception ex)
        {
            Log.Error("Umwandlung konnte nicht gestartet werden.", ex);
            MessageCard.Show("Fehler", "Die Umwandlung konnte nicht gestartet werden: " + ex.Message);
        }
    }

    readonly List<CancellationTokenSource> _jobs = [];

    void UpdateBusy(string? text) => _tray?.SetBusy(text, _jobs.Count > 0 ? CancelAllJobs : null);

    void CancelAllJobs()
    {
        foreach (var c in _jobs.ToArray()) c.Cancel();
    }

    /// <summary>Läuft ohne Fenster: Fortschritt steht im Tooltip des Symbols, am Ende kommt eine Benachrichtigung.</summary>
    async Task RunConversionAsync(ConversionPlan plan)
    {
        var name = Path.GetFileName(plan.OutputPath);
        var cts = new CancellationTokenSource();
        _jobs.Add(cts);
        UpdateBusy($"Convy – {name}");
        var reporter = new Progress<ConversionProgress>(p =>
        {
            if (_jobs.Contains(cts) && !p.Finished && !string.IsNullOrWhiteSpace(p.Status))
                UpdateBusy($"Convy {p.Status} – {name}");
        });
        try
        {
            var status = await _conversion.ConvertAsync(plan, reporter, cts.Token).ConfigureAwait(true);
            Log.Info("Umwandlung fertig: " + plan.OutputPath + " – " + status);
            if (_settings.NotifyWhenDone)
                try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        }
        catch (OperationCanceledException)
        {
            _tray?.Notify("Convy", "Umwandlung abgebrochen.");
        }
        catch (Exception ex)
        {
            Log.Error("Umwandlung fehlgeschlagen.", ex);
            MessageCard.Show("Umwandlung fehlgeschlagen", ex.Message);
        }
        finally
        {
            _jobs.Remove(cts);
            cts.Dispose();
            UpdateBusy(_jobs.Count > 0 ? $"Convy – {_jobs.Count} Umwandlung(en) laufen" : null);
        }
    }

    static void RevealInExplorer(string path)
    {
        try
        {
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", path }, UseShellExecute = true });
        }
        catch (Exception ex) { Log.Error("Explorer konnte nicht geöffnet werden.", ex); }
    }

    Task<bool> DownloadFfmpegAsync() => DownloadToolAsync("FFmpeg", FfmpegDownloader.DownloadAsync);

    async Task<bool> DownloadToolAsync(string name, Func<IProgress<double>, CancellationToken, Task> download)
    {
        var cts = new CancellationTokenSource();
        _jobs.Add(cts);
        UpdateBusy($"Convy – {name} wird geladen");
        try
        {
            var reporter = new Progress<double>(f => UpdateBusy($"Convy {f * 100:0} % – {name} wird geladen"));
            await download(reporter, cts.Token).ConfigureAwait(true);
            _settingsWindow?.SetFfmpegStatus(FfmpegStatusText());
            _tray?.Notify("Convy", name + " ist bereit.");
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Log.Error(name + "-Download fehlgeschlagen.", ex);
            MessageCard.Show("Download fehlgeschlagen", name + " konnte nicht geladen werden: " + ex.Message);
            return false;
        }
        finally
        {
            _jobs.Remove(cts);
            cts.Dispose();
            UpdateBusy(_jobs.Count > 0 ? $"Convy – {_jobs.Count} Aufgabe(n) laufen" : null);
        }
    }

    // ---- Updates

    void StartUpdateChecks()
    {
        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        _updateTimer.Tick += (_, _) => _ = CheckForUpdatesAsync(manual: false);
        _updateTimer.Start();
        var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        first.Tick += (_, _) =>
        {
            first.Stop();
            _ = CheckForUpdatesAsync(manual: false);
        };
        first.Start();
    }

    async Task CheckForUpdatesAsync(bool manual)
    {
        if (_updateBusy) return;
        if (!manual && !_settings.CheckForUpdates) return;
        _updateBusy = true;
        try
        {
            if (_updates.Installed)
            {
                if (manual) _tray?.Notify("Convy", "Update " + _updates.InstalledVersionText + " ist installiert. Neu starten, um es zu nutzen.", RestartForUpdate);
                return;
            }
            var info = await _updates.CheckAsync().ConfigureAwait(true);
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            if (info is null)
            {
                if (manual) _tray?.Notify("Convy", "Du hast die neueste Version (" + Version + ").");
                return;
            }

            if (_settings.InstallUpdatesAutomatically || manual)
            {
                _tray?.Notify("Convy", "Update " + info.Tag + " wird geladen …");
                if (await _updates.DownloadAndInstallAsync().ConfigureAwait(true))
                {
                    _tray?.SetUpdateItem("Neu starten (Update " + info.Tag + ")", RestartForUpdate);
                    _tray?.Notify("Convy " + info.Tag + " ist installiert", "Klicken zum Neustart, sonst gilt es beim nächsten Start.", RestartForUpdate);
                }
                else
                {
                    _tray?.SetUpdateItem("Update " + info.Tag + " im Browser öffnen", () => OpenUrl(info.PageUrl));
                    _tray?.Notify("Convy", "Das Update konnte nicht automatisch installiert werden. Klicken, um die Seite zu öffnen.", () => OpenUrl(info.PageUrl));
                }
            }
            else
            {
                _tray?.SetUpdateItem("Update " + info.Tag + " installieren", () => _ = CheckForUpdatesAsync(manual: true));
                _tray?.Notify("Convy", "Update " + info.Tag + " ist verfügbar.", () => _ = CheckForUpdatesAsync(manual: true));
            }
        }
        catch (Exception ex)
        {
            Log.Error("Update-Ablauf fehlgeschlagen.", ex);
        }
        finally
        {
            _updateBusy = false;
        }
    }

    void RestartForUpdate()
    {
        UpdateService.RestartApp();
        Shutdown();
    }

    static void OpenUrl(string url)
    {
        try { if (!string.IsNullOrWhiteSpace(url)) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error("Link konnte nicht geöffnet werden.", ex); }
    }

    static string FilterFor(OutputFormat format)
    {
        var ext = format.Extension.TrimStart('.');
        return $"{format.Label} (*.{ext})|*.{ext}|Alle Dateien|*.*";
    }

    void StartFileTest()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Datei für Convy wählen",
            Filter = "Medien|*.mp4;*.mkv;*.mov;*.webm;*.avi;*.wmv;*.m4v;*.mp3;*.wav;*.flac;*.ogg;*.m4a;*.aac;*.wma;*.opus;*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif;*.tif;*.tiff;*.ico|Alle Dateien|*.*"
        };
        if (dlg.ShowDialog() == true)
            OpenMenuForFile(dlg.FileName, centered: true);
    }

    void ShowSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(_settings, AppPaths.DataDirectory, FfmpegStatusText(), OnSettingsChanged,
            downloadFfmpeg: () => _ = DownloadFfmpegAsync(),
            checkUpdates: () => _ = CheckForUpdatesAsync(manual: true));
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    void OnSettingsChanged()
    {
        if (_hook is not null) _hook.HoldMilliseconds = _settings.HoldMilliseconds;
        _settingsWindow?.SetFfmpegStatus(FfmpegStatusText());
    }

    string FfmpegStatusText()
    {
        var found = _conversion.LocateFfmpeg();
        if (found is not null)
            return "Gefunden: " + found.Ffmpeg + (found.Ffprobe is null ? " – ffprobe fehlt" : "");
        return "Nicht gefunden (nur für Video und Audio nötig)";
    }

    void RunSelfTest()
    {
        var path = Path.Combine(AppPaths.AppDirectory, "convy-selbsttest.txt");
        try
        {
            var cats = FileClassifier.CategoriesForFile("Garten.mp4");
            var layout = MenuLayoutEngine.Build(new MenuLayoutRequest
            {
                CenterRect = RectD.FromCenter(400, 300, 64, 80),
                WorkArea = new RectD(0, 0, 800, 600),
                Categories = cats,
                OpenCategory = CategoryKind.Audio,
                FormatIds = ["mp3", "wav", "flac"],
                OpenFormatId = "mp3",
                ProfileIds = ["high", "small"],
                ShowEstimate = true
            });
            var ok = layout.Categories.Count == 3 && layout.Formats.Count == 3 && layout.Profiles.Count == 2
                     && layout.OverlayBounds.IsFullyInside(layout.WorkArea);
            var interactionReport = ok ? InteractionSelfTest.Run() : "";
            File.WriteAllText(path, ok
                ? $"Convy {Version} Selbsttest: in Ordnung.\r\nKategorien, Layout und Schätzung sind bereit.\r\n" + interactionReport
                : $"Convy {Version} Selbsttest: Layoutfehler.\r\n");
            Environment.ExitCode = ok ? 0 : 2;
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, "Selbsttest fehlgeschlagen: " + ex + "\r\n");
            Environment.ExitCode = 1;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _updateTimer?.Stop();
        CloseMenu();
        _hook?.Dispose();
        _tray?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    static bool HasFlag(string[] args, string flag)
        => args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

    static string? ArgValue(string[] args, string flag)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (!string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) continue;
            if (i + 1 < args.Length && !args[i + 1].StartsWith('-')) return args[i + 1];
            return null;
        }
        // --screenshot=path
        var prefix = flag + "=";
        return args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))? [prefix.Length..];
    }
}
