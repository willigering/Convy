using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Convy.App.Services;
using Convy.App.Views;
using Convy.Core;

namespace Convy.App.Preview;

internal static class ScreenshotRunner
{
    public static void Run(string outputDirectory, bool stayOpen)
    {
        Directory.CreateDirectory(outputDirectory);
        const double w = 1100;
        const double h = 700;

        var host = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = false,
            Background = Brushes.Black,
            ResizeMode = ResizeMode.NoResize,
            Width = w,
            Height = h,
            Left = 0,
            Top = 0,
            ShowInTaskbar = false,
            Title = "Convy Vorschau",
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Topmost = true
        };

        var root = new Grid();
        var wallpaper = new Image
        {
            Stretch = Stretch.UniformToFill,
            Source = LoadWallpaper()
        };
        root.Children.Add(wallpaper);
        // leichte Abdunkelung, damit das Glas besser sitzt
        root.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(0x40, 0x08, 0x06, 0x14)), IsHitTestVisible = false });

        var menuHost = new Grid();
        root.Children.Add(menuHost);
        host.Content = root;
        host.Show();
        host.UpdateLayout();

        var info = new MediaInfo
        {
            Duration = TimeSpan.FromSeconds(150),
            Width = 1920,
            Height = 1080,
            Fps = 30,
            SampleRate = 48000,
            Channels = 2,
            HasVideo = true,
            HasAudio = true,
            FileSize = 40_000_000
        };

        // Datei etwas links der Mitte, damit der Audio-Zweig nach rechts Platz hat
        var work = new RectD(0, 0, w, h);
        var center = RectD.FromCenter(430, 330, 92, 96);

        using var tmp = new TempFile("Garten.mp4");
        var menu = new RadialMenuWindow();
        menu.Open(tmp.Path, center, work, info, drawPlaceholder: true, displayName: "Garten.mp4");
        // Das Menü ist ein eigenes Fenster. Für die Aufnahme setzen wir es exakt über den Host.
        menu.Left = host.Left;
        menu.Top = host.Top;
        menu.Width = w;
        menu.Height = h;
        menu.ForceBranch(CategoryKind.Audio, "mp3", "high");
        Pump();
        CaptureComposite(host, menu, Path.Combine(outputDirectory, "01-audio-mp3.png"), (int)w, (int)h);

        menu.ForceBranch(CategoryKind.Video, "mp4", "small");
        Pump();
        CaptureComposite(host, menu, Path.Combine(outputDirectory, "02-video-zweig.png"), (int)w, (int)h);

        menu.ForceBranch(CategoryKind.Image, "png", "high");
        Pump();
        CaptureComposite(host, menu, Path.Combine(outputDirectory, "05-einzelbild.png"), (int)w, (int)h);

        menu.CloseMenu();
        menu.Close();

        // Fortschritt auf dem gleichen Hintergrund
        var card = new MessageCard("FFmpeg fehlt", "Für Video- und Audio-Umwandlungen braucht Convy FFmpeg. Soll es jetzt heruntergeladen werden (ca. 150 MB, einmalig)? Bilder funktionieren auch ohne.", "Herunterladen", "Später");
        card.WindowStartupLocation = WindowStartupLocation.Manual;
        card.Left = host.Left + (w - card.Width) / 2;
        card.Top = host.Top + (h - card.Height) / 2;
        card.Show();
        Pump();
        CaptureComposite(host, card, Path.Combine(outputDirectory, "03-meldung.png"), (int)w, (int)h);
        card.Close();

        var settings = new SettingsWindow(new AppSettings { HoldMilliseconds = 500, Autostart = false },
            Path.GetTempPath(),
            "Nicht gefunden (nur für Video und Audio nötig)",
            () => { });
        settings.WindowStartupLocation = WindowStartupLocation.Manual;
        settings.Left = host.Left + (w - settings.Width) / 2;
        settings.Top = host.Top + (h - settings.Height) / 2;
        settings.Show();
        Pump();
        CaptureComposite(host, settings, Path.Combine(outputDirectory, "04-einstellungen.png"), (int)w, (int)h);
        for (var page = 1; page < 4; page++)
        {
            settings.SelectPage(page);
            Pump();
            CaptureComposite(host, settings, Path.Combine(outputDirectory, $"06-einstellungen-{page}.png"), (int)w, (int)h);
        }
        settings.SelectPage(0);
        using (var tray = new TrayService())
        {
            var popup = tray.CreateMenu();
            popup.PlacementTarget = host;
            popup.Placement = System.Windows.Controls.Primitives.PlacementMode.Center;
            popup.IsOpen = true;
            Pump();
            popup.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(popup.ActualWidth),
                (int)Math.Ceiling(popup.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(popup);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(outputDirectory, "07-tray-menu.png"))) png.Save(stream);
            popup.IsOpen = false;
        }


        if (stayOpen)
        {
            // Menü wieder öffnen, damit man es anschauen kann
            var live = new RadialMenuWindow();
            live.Open(tmp.Path, center, work, info, true, "Garten.mp4");
            live.Left = host.Left;
            live.Top = host.Top;
            live.Width = w;
            live.Height = h;
            live.ForceBranch(CategoryKind.Audio, "mp3", "high");
            live.RequestClose += () => { live.Close(); settings.Close(); host.Close(); };
            // settings already shown? closed above. Keep host + live menu.
            settings.Close();
        }
        else
        {
            settings.Close();
            host.Close();
        }
    }

    static BitmapSource? LoadWallpaper()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/preview-wallpaper.png");
            var img = new BitmapImage();
            img.BeginInit();
            img.UriSource = uri;
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch
        {
            return null;
        }
    }

    static void Pump()
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ApplicationIdle,
            new Action(() => frame.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        // ein zweites Mal, damit Effekte und Schrift greifen
        frame = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ContextIdle,
            new Action(() => frame.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    static void CaptureComposite(Window background, Window overlay, string path, int w, int h)
    {
        background.UpdateLayout();
        overlay.UpdateLayout();
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(background);

        // Overlay transparent über den Hintergrund zeichnen
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawImage(rtb, new Rect(0, 0, w, h));
            var overlayBmp = Render(overlay, (int)Math.Ceiling(overlay.ActualWidth), (int)Math.Ceiling(overlay.ActualHeight));
            var ox = overlay.Left - background.Left;
            var oy = overlay.Top - background.Top;
            dc.DrawImage(overlayBmp, new Rect(ox, oy, overlay.ActualWidth, overlay.ActualHeight));
        }
        var composed = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        composed.Render(dv);
        Save(composed, path);
    }

    static RenderTargetBitmap Render(Visual visual, int w, int h)
    {
        w = Math.Max(1, w);
        h = Math.Max(1, h);
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        return rtb;
    }

    static void Save(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    sealed class TempFile : IDisposable
    {
        public string Path { get; }
        public TempFile(string name)
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "convy-preview");
            Directory.CreateDirectory(dir);
            Path = System.IO.Path.Combine(dir, name);
            if (!File.Exists(Path)) File.WriteAllBytes(Path, [0]);
        }
        public void Dispose() { }
    }
}
