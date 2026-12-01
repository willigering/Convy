using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Convy.App.Services;
using Convy.App.Views;
using Convy.Core;
using SixLabors.ImageSharp.PixelFormats;

namespace Convy.App.Preview;

/// <summary>Windows integration check: physical menu coordinates → selected plan → actual output file.</summary>
internal static class InteractionSelfTest
{
    public static string Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Convy-SelfTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        RadialMenuWindow? menu = null;
        SettingsWindow? settingsWindow = null;
        try
        {
            var source = Path.Combine(directory, "Original.png");
            using (var image = new SixLabors.ImageSharp.Image<Rgba32>(64, 48, new Rgba32(100, 60, 170)))
                SixLabors.ImageSharp.ImageExtensions.SaveAsPng(image, source);
            var original = File.ReadAllBytes(source);
            var work = SystemParameters.WorkArea;
            menu = new RadialMenuWindow();
            ConversionPlan? chosen = null;
            var chosenCount = 0;
            menu.ProfileChosen += plan => { chosen = plan; chosenCount++; };
            menu.Open(source, RectD.FromCenter(work.Left + work.Width / 2, work.Top + work.Height / 2, 64, 80),
                new RectD(work.Left, work.Top, work.Width, work.Height), ImageConversion.Probe(source), true);
            menu.UpdateLayout();
            Point Screen(RectD bounds) => menu.PointToScreen(new Point(bounds.CenterX - work.Left, bounds.CenterY - work.Top));
            void Hover(RectD bounds)
            {
                var point = Screen(bounds);
                menu.TrackPhysical((int)point.X, (int)point.Y);
            }
            Hover(menu.Layout!.Categories.Single().Bounds);
            Require(menu.Layout!.Formats.Count > 0, "Kategorie öffnet keine Formate.");
            Hover(menu.Layout.Formats.Single(t => t.Id == "jpg").Bounds);
            Require(menu.Layout!.Profiles.Count > 0, "Format öffnet keine Qualitätsprofile.");
            var target = Screen(menu.Layout.Profiles.Single(t => t.Id == "high").Bounds);
            menu.ClickPhysical((int)target.X, (int)target.Y);
            menu.ClickPhysical((int)target.X, (int)target.Y);
            Require(chosen is not null && chosenCount == 1, "Profilwahl fehlt oder wurde doppelt ausgelöst.");
            menu.CloseMenu();
            menu.Close();
            menu = null;

            var settings = new AppSettings();
            var output = OutputNaming.BuildPath(source, chosen!.Format, chosen.Profile, settings);
            var service = new ConversionService(directory, directory, () => null);
            service.ConvertAsync(chosen with { OutputPath = output }, new Progress<ConversionProgress>(), CancellationToken.None)
                .GetAwaiter().GetResult();
            using var result = SixLabors.ImageSharp.Image.Load(output);
            Require(result.Width == 64 && result.Height == 48, "Ausgabebild hat falsche Maße.");
            Require(original.SequenceEqual(File.ReadAllBytes(source)), "Original wurde verändert.");
            Require(output != source && new FileInfo(output).Length > 0, "Ausgabedatei fehlt.");

            settingsWindow = new SettingsWindow(settings, directory, "Test ohne FFmpeg", () => { });
            settingsWindow.Show();
            settingsWindow.UpdateLayout();
            var nav = Descendants(settingsWindow).OfType<ListBox>().Single();
            Require(nav.Items.Count == 4, "Einstellungsseiten fehlen.");
            for (var i = 0; i < nav.Items.Count; i++)
            {
                nav.SelectedIndex = i;
                settingsWindow.UpdateLayout();
            }
            var notification = Descendants(settingsWindow).OfType<CheckBox>()
                .Single(c => (c.Content as TextBlock)?.Text == "Benachrichtigung nach Abschluss");
            notification.IsChecked = false;
            Require(!SettingsStore.Load(directory).NotifyWhenDone, "Schalter wurde nicht gespeichert.");
            settingsWindow.Close();
            settingsWindow = null;

            using var tray = new TrayService();
            var invoked = false;
            tray.OpenSettings = () => invoked = true;
            var contextMenu = tray.CreateMenu();
            var settingsItem = contextMenu.Items.OfType<MenuItem>().Single(i => (string?)i.Header == "Einstellungen");
            settingsItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            // The action is intentionally queued until popup capture has been released.
            var frame = new System.Windows.Threading.DispatcherFrame();
            Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            Require(invoked, "Tray-Aktion wurde nicht ausgeführt.");
            return "Interaktion: Kategorie → JPG → hohe Qualität gewählt (einmalig).\r\n" +
                   "Bildumwandlung: PNG → JPG geschrieben und geladen; Original unverändert.\r\n" +
                   "Oberfläche: vier Einstellungsseiten, gespeicherter Schalter und Tray-Aktion geprüft.\r\n" +
                   "Physischer Langklick im Windows-Explorer benötigt zusätzlich eine manuelle Prüfung.\r\n";
        }
        finally
        {
            menu?.CloseMenu();
            menu?.Close();
            settingsWindow?.Close();
            try { Directory.Delete(directory, recursive: true); } catch { }
        }
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
