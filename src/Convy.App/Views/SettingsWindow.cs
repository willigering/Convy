using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Convy.App.Infrastructure;
using Convy.Core;
using Microsoft.Win32;

namespace Convy.App.Views;

internal sealed class SettingsWindow : GlassWindowBase
{
    readonly TextBlock _holdValue;
    readonly TextBlock _ffmpegStatus;
    readonly TextBlock _example;
    readonly TextBlock _folderText;
    readonly TextBox _customNote;
    readonly AppSettings _settings;
    readonly string _dataDirectory;
    readonly Action _onChanged;
    bool _loading = true;
    RadioButton? _nextToOriginal;
    readonly ListBox _navigation;

    public SettingsWindow(AppSettings settings, string dataDirectory, string? ffmpegStatus, Action onChanged,
        Action? downloadFfmpeg = null, Action? checkUpdates = null)
        : base("Convy · Einstellungen", 940, 680)
    {
        _settings = settings;
        _dataDirectory = dataDirectory;
        _onChanged = onChanged;

        Body.Margin = new Thickness(0);
        var shell = new Grid();
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var nav = new ListBox { Style = (Style)FindResource("NavListBox"), Margin = new Thickness(12, 16, 12, 12) };
        _navigation = nav;
        var sidebar = new DockPanel { Background = (Brush)FindResource("BgBrush") };
        var brand = Section("CONVY");
        brand.Margin = new Thickness(24, 20, 0, 12);
        DockPanel.SetDock(brand, Dock.Top);
        sidebar.Children.Add(brand);
        var version = BodyText("Gering Digital  ·  " + App.Version);
        version.Margin = new Thickness(24, 12, 12, 20);
        DockPanel.SetDock(version, Dock.Bottom);
        sidebar.Children.Add(version);
        sidebar.Children.Add(nav);
        shell.Children.Add(sidebar);
        var pages = new Grid();
        Grid.SetColumn(pages, 1);
        shell.Children.Add(pages);
        Body.Children.Add(shell);
        var pageViews = new List<ScrollViewer>();
        StackPanel Page(string name, string subtitle)
        {
            nav.Items.Add(name);
            var panel = new StackPanel { Margin = new Thickness(28, 12, 28, 28) };
            var heading = LabelText(name);
            heading.FontSize = 24;
            heading.Margin = new Thickness(0, 0, 0, 6);
            panel.Children.Add(heading);
            panel.Children.Add(BodyText(subtitle));
            var viewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = panel,
                Visibility = Visibility.Collapsed
            };
            pages.Children.Add(viewer);
            pageViews.Add(viewer);
            return panel;
        }
        StackPanel Card(StackPanel page, string title)
        {
            var content = new StackPanel();
            content.Children.Add(Section(title));
            page.Children.Add(new Border { Style = (Style)FindResource("SettingsCard"), Margin = new Thickness(0, 16, 0, 0), Child = content });
            return content;
        }
        var general = Page("Allgemein", "Datei gedrückt halten, Format wählen, umwandeln.");
        var output = Page("Ausgabe", "Speicherort und Dateinamen deiner Umwandlungen.");
        var updates = Page("Updates", "Convy aktuell halten.");
        var tools = Page("Audio & Video", "FFmpeg für die Verarbeitung von Audio und Video.");
        nav.SelectionChanged += (_, _) =>
        {
            for (var i = 0; i < pageViews.Count; i++)
                pageViews[i].Visibility = i == nav.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
        };
        var stack = Card(general, "Bedienung");

        // ---- Haltezeit
        stack.Children.Add(LabelText("Haltezeit"));
        stack.Children.Add(BodyText("So lange die linke Maustaste auf einer Datei gehalten wird, bis das Menü erscheint."));
        var hold = new Slider
        {
            Style = (Style)FindResource("LilacSlider"),
            Minimum = LayoutMetrics.MinHoldMilliseconds,
            Maximum = LayoutMetrics.MaxHoldMilliseconds,
            Value = settings.HoldMilliseconds,
            TickFrequency = 50,
            IsSnapToTickEnabled = true,
            Margin = new Thickness(0, 8, 0, 0)
        };
        _holdValue = LabelText($"{settings.HoldMilliseconds} ms");
        hold.ValueChanged += (_, _) =>
        {
            _settings.HoldMilliseconds = (int)hold.Value;
            _holdValue.Text = _settings.HoldMilliseconds + " ms";
            Persist();
        };
        var holdRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(_holdValue, Dock.Right);
        _holdValue.VerticalAlignment = VerticalAlignment.Center;
        _holdValue.Margin = new Thickness(12, 8, 0, 0);
        holdRow.Children.Add(_holdValue);
        holdRow.Children.Add(hold);
        stack.Children.Add(holdRow);

        // ---- Start
        stack = Card(general, "Hintergrundbetrieb");
        stack.Children.Add(Check("Mit Windows starten", settings.Autostart, v =>
        {
            _settings.Autostart = v;
            Autostart.Set(v, AppPaths.ExePath);
        }));

        // ---- Speicherort
        stack = Card(output, "Speicherort");
        _nextToOriginal = Radio("output", "Neben dem Original (empfohlen)", settings.OutputMode == OutputMode.NextToOriginal, () => _settings.OutputMode = OutputMode.NextToOriginal);
        stack.Children.Add(_nextToOriginal);
        stack.Children.Add(Radio("output", "Jedes Mal nachfragen („Speichern als …“)", settings.OutputMode == OutputMode.AskEachTime, () => _settings.OutputMode = OutputMode.AskEachTime));
        stack.Children.Add(Radio("output", "In einem festen Ordner", settings.OutputMode == OutputMode.FixedFolder, () =>
        {
            _settings.OutputMode = OutputMode.FixedFolder;
        }));
        _folderText = BodyText(string.IsNullOrWhiteSpace(settings.OutputFolder) ? "Kein Ordner gewählt." : settings.OutputFolder!);
        _folderText.Margin = new Thickness(0, 8, 0, 8);
        _folderText.TextWrapping = TextWrapping.Wrap;
        stack.Children.Add(_folderText);
        stack.Children.Add(PillButton("Ordner wählen…", ChooseFolder, new Thickness(24, 0, 0, 4)));

        // ---- Dateiname
        stack = Card(output, "Dateiname");
        stack.Children.Add(Radio("note", "Profil anhängen (z. B. _kleine-datei-720p)", settings.NameNote == NameNoteMode.Profile, () => _settings.NameNote = NameNoteMode.Profile));
        stack.Children.Add(Radio("note", "Eigener Vermerk:", settings.NameNote == NameNoteMode.Custom, () => _settings.NameNote = NameNoteMode.Custom));
        _customNote = new TextBox
        {
            Text = settings.CustomNote,
            Margin = new Thickness(24, 2, 0, 4),
            Padding = new Thickness(6, 4, 6, 4),
            FontFamily = Theme.Inter,
            FontSize = 13.5,
            Foreground = Brushes.White,
            CaretBrush = Brushes.White,

            MaxLength = 40
        };
        _customNote.TextChanged += (_, _) =>
        {
            if (_loading) return;
            _settings.CustomNote = OutputNaming.CleanFileNamePart(_customNote.Text);
            Persist();
        };
        stack.Children.Add(_customNote);
        stack.Children.Add(Radio("note", "Kein Vermerk", settings.NameNote == NameNoteMode.None, () => _settings.NameNote = NameNoteMode.None));
        _example = BodyText("");
        _example.Margin = new Thickness(24, 4, 0, 0);
        _example.Foreground = Theme.TagBrush;
        stack.Children.Add(_example);

        // ---- Weitere
        stack = Card(general, "Benachrichtigungen");
        stack.Children.Add(Check("Benachrichtigung nach Abschluss", settings.NotifyWhenDone, v => _settings.NotifyWhenDone = v));

        // ---- Updates
        stack = Card(updates, "Aktualisierungen");
        stack.Children.Add(Check("Automatisch nach Updates suchen", settings.CheckForUpdates, v => _settings.CheckForUpdates = v));
        stack.Children.Add(Check("Updates automatisch installieren", settings.InstallUpdatesAutomatically, v => _settings.InstallUpdatesAutomatically = v));
        if (checkUpdates is not null)
            stack.Children.Add(PillButton("Jetzt nach Updates suchen", checkUpdates, new Thickness(0, 2, 0, 0)));

        // ---- FFmpeg
        stack = Card(tools, "FFmpeg");
        _ffmpegStatus = BodyText(ffmpegStatus ?? "FFmpeg-Status unbekannt.");
        _ffmpegStatus.Margin = new Thickness(0, 4, 0, 8);
        stack.Children.Add(_ffmpegStatus);
        var ffRow = new StackPanel { Orientation = Orientation.Horizontal };
        if (downloadFfmpeg is not null)
        {
            var dl = PillButton("FFmpeg herunterladen", downloadFfmpeg, new Thickness(0, 0, 8, 0));
            ffRow.Children.Add(dl);
        }
        ffRow.Children.Add(PillButton("Pfad wählen…", () =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "ffmpeg.exe wählen",
                Filter = "ffmpeg|ffmpeg.exe|Alle Dateien|*.*",
                FileName = "ffmpeg.exe"
            };
            if (dlg.ShowDialog(this) == true)
            {
                _settings.FfmpegPath = dlg.FileName;
                Persist();
            }
        }, new Thickness(0)));
        stack.Children.Add(ffRow);
        var hint = BodyText("Bilder brauchen kein FFmpeg. Für Video und Audio lädt Convy FFmpeg auf Wunsch herunter.");
        hint.FontSize = 12.5;
        hint.Foreground = Theme.MuteBrush;
        hint.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(hint);

        var footer = new TextBlock
        {
            Text = "Made by Gering Digital  ·  Version " + App.Version,
            FontFamily = Theme.Inter,
            FontSize = 12.5,
            Foreground = Theme.EstimateBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 18, 0, 4)
        };
        stack.Children.Add(footer);

        nav.SelectedIndex = 0;

        _loading = false;
        UpdateExample();
    }

    internal void SelectPage(int index) => _navigation.SelectedIndex = index;

    public void SetFfmpegStatus(string text) => _ffmpegStatus.Text = text;

    void ChooseFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Zielordner wählen" };
        if (!string.IsNullOrWhiteSpace(_settings.OutputFolder)) dlg.InitialDirectory = _settings.OutputFolder;
        if (dlg.ShowDialog(this) == true)
        {
            _settings.OutputFolder = dlg.FolderName;
            _folderText.Text = dlg.FolderName;
            Persist();
        }
    }

    void Persist()
    {
        if (_loading) return;
        SettingsStore.Save(_dataDirectory, _settings);
        UpdateExample();
        _onChanged();
    }

    void UpdateExample()
    {
        var format = ConversionCatalog.FindFormat(MediaFamily.Video, CategoryKind.Video, "mp4");
        var profile = format?.Profiles.FirstOrDefault(p => p.Id == "small");
        if (format is null || profile is null) return;
        var note = OutputNaming.Note(_settings.NameNote, _settings.CustomNote, profile);
        _example.Text = "Beispiel: Urlaub" + note + ".mp4";
    }

    CheckBox Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckBox
        {
            Style = (Style)FindResource("ToggleSwitch"),
            Content = new TextBlock
            {
                Text = text,
                FontFamily = Theme.Inter,
                FontSize = 14,
                Foreground = Theme.EstimateBrush,
                TextWrapping = TextWrapping.Wrap
            },
            IsChecked = value,
            Margin = new Thickness(0, 4, 0, 4),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        box.Checked += (_, _) => { set(true); Persist(); };
        box.Unchecked += (_, _) => { set(false); Persist(); };
        return box;
    }

    RadioButton Radio(string group, string text, bool value, Action select)
    {
        var radio = new RadioButton
        {
            Style = (Style)FindResource("ChoiceRow"),
            GroupName = group,
            IsChecked = value,
            Content = new TextBlock
            {
                Text = text,
                FontFamily = Theme.Inter,
                FontSize = 14,
                Foreground = Theme.EstimateBrush,
                TextWrapping = TextWrapping.Wrap
            },
            Margin = new Thickness(0, 3, 0, 3),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        radio.Checked += (_, _) =>
        {
            if (_loading) return;
            if (group == "output" && text == "In einem festen Ordner" && string.IsNullOrWhiteSpace(_settings.OutputFolder))
            {
                ChooseFolder();
                if (string.IsNullOrWhiteSpace(_settings.OutputFolder))
                {
                    radio.IsChecked = false;
                    if (_nextToOriginal is not null) _nextToOriginal.IsChecked = true;
                    return;
                }
            }
            select();
            Persist();
        };
        return radio;
    }

    static TextBlock Section(string text) => new()
    {
        Text = text,
        FontFamily = Theme.Inter,
        FontSize = 15,
        FontWeight = FontWeights.SemiBold,
        Foreground = Theme.LilacBrush,
        Margin = new Thickness(0, 0, 0, 12)
    };

    static TextBlock LabelText(string text) => new()
    {
        Text = text,
        FontFamily = Theme.Inter,
        FontSize = 14.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = Brushes.White
    };

    static TextBlock BodyText(string text) => new()
    {
        Text = text,
        FontFamily = Theme.Inter,
        FontSize = 13.5,
        Foreground = Theme.EstimateBrush,
        TextWrapping = TextWrapping.Wrap
    };

    static Button PillButton(string text, Action click, Thickness margin)
    {
        var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left, Margin = margin };
        Theme.StyleFlatButton(b, accent: true);
        b.Padding = new Thickness(14, 6, 14, 6);
        b.FontSize = 13.5;
        b.Click += (_, _) => click();
        return b;
    }
}
