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
    public const string Version = "0.1.0";

    Mutex? _mutex;
    MouseHoldHook? _hook;
    TrayService? _tray;
    AppSettings _settings = new();
    ConversionService _conversion = null!;
    RadialMenuWindow? _menu;
    SettingsWindow? _settingsWindow;
    bool _paused;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, ev) =>
        {
            Log.Error("Unbehandelte Ausnahme.", ev.Exception);
            ev.Handled = true;
        };

        var args = e.Args;
        Log.Init(AppPaths.DataDirectory);
        _settings = SettingsStore.Load(AppPaths.DataDirectory);
        _settings.Autostart = Autostart.IsEnabled();
        _paused = _settings.Paused;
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

        if (!EnsureSingleInstance())
        {
            Shutdown();
            return;
        }

        _tray = new TrayService
        {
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
        _hook.Start();
        Log.Info($"Convy {Version} gestartet. Haltezeit={_settings.HoldMilliseconds} ms portable={AppPaths.IsPortable}");

        if (HasFlag(args, "--test-file"))
        {
            var path = ArgValue(args, "--test-file");
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                Dispatcher.BeginInvoke(() => OpenMenuForFile(path, centered: true));
        }
    }

    bool EnsureSingleInstance()
    {
        _mutex = new Mutex(true, @"Local\GeringDigital.Convy", out var created);
        if (created) return true;
        Log.Info("Convy läuft bereits – zweite Instanz wird beendet.");
        return false;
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

    void OnHoldReached(int physicalX, int physicalY)
    {
        if (_paused) return;
        var located = FileLocator.TryGetFileAt(physicalX, physicalY);
        if (located is null || !FileClassifier.IsSupported(located.Path)) return;
        OpenMenuAt(located.Path, located.BoundsPhysical, located.BoundsAreExact, physicalX, physicalY);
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
        _hook?.NotifyMenuOpened();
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
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            try
            {
                var info = _conversion.Probe(captured);
                if (_menu is { IsVisible: true }) _menu.UpdateMediaInfo(info);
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

    void OnProfileChosen(ConversionPlan plan)
    {
        CloseMenu();
        if (_conversion.NeedsFfmpeg(plan) && _conversion.LocateFfmpeg() is null)
        {
            MessageCard.Show(
                "FFmpeg fehlt",
                "Für Video- und Audio-Umwandlungen wird FFmpeg benötigt. Bilder funktionieren ohne FFmpeg. Unter Einstellungen können Sie den Pfad zu ffmpeg.exe festlegen.");
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = "Speichern als …",
            InitialDirectory = Path.GetDirectoryName(plan.OutputPath) ?? "",
            FileName = Path.GetFileName(plan.OutputPath),
            AddExtension = true,
            DefaultExt = plan.Format.Extension.TrimStart('.'),
            Filter = FilterFor(plan.Format),
            OverwritePrompt = true
        };
        if (dlg.ShowDialog() != true) return;

        var dest = dlg.FileName;
        if (OutputPaths.SamePath(plan.SourcePath, dest))
        {
            dest = OutputPaths.AvoidOverwrite(plan.SourcePath, dest);
            MessageCard.Show(
                "Original bleibt erhalten",
                "Die Originaldatei wird nicht überschrieben. Die Umwandlung wird unter folgendem Namen gespeichert:\n" + Path.GetFileName(dest));
        }

        var final = plan with { OutputPath = dest };
        _ = RunConversionAsync(final);
    }

    async Task RunConversionAsync(ConversionPlan plan)
    {
        var progress = new ProgressWindow(Path.GetFileName(plan.OutputPath));
        progress.Show();
        var reporter = new Progress<ConversionProgress>(p => progress.Report(p));
        try
        {
            await _conversion.ConvertAsync(plan, reporter, progress.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            progress.MarkCancelled();
        }
        catch (Exception ex)
        {
            Log.Error("Umwandlung fehlgeschlagen.", ex);
            progress.MarkFailed(ex.Message);
        }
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
        _settingsWindow = new SettingsWindow(_settings, AppPaths.DataDirectory, FfmpegStatusText(), OnSettingsChanged);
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
            File.WriteAllText(path, ok
                ? "Convy 0.1.0 Selbsttest: in Ordnung.\r\nKategorien, Layout und Schätzung sind bereit.\r\n"
                : "Convy 0.1.0 Selbsttest: Layoutfehler.\r\n");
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
