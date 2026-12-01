using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Convy.App.Infrastructure;
using Convy.Core;
using Microsoft.Win32;

namespace Convy.App.Views;

internal sealed class SettingsWindow : GlassWindowBase
{
    readonly Slider _hold;
    readonly TextBlock _holdValue;
    readonly CheckBox _autostart;
    readonly TextBlock _ffmpegStatus;
    readonly AppSettings _settings;
    readonly string _dataDirectory;
    readonly Action _onChanged;

    public SettingsWindow(AppSettings settings, string dataDirectory, string? ffmpegStatus, Action onChanged)
        : base("Einstellungen", 470, 500)
    {
        _settings = settings;
        _dataDirectory = dataDirectory;
        _onChanged = onChanged;

        _hold = new Slider
        {
            Minimum = LayoutMetrics.MinHoldMilliseconds,
            Maximum = LayoutMetrics.MaxHoldMilliseconds,
            Value = settings.HoldMilliseconds,
            TickFrequency = 50,
            IsSnapToTickEnabled = true,
            Margin = new Thickness(0, 8, 0, 0)
        };
        _holdValue = LabelText($"{settings.HoldMilliseconds} ms");
        _hold.ValueChanged += (_, _) =>
        {
            _settings.HoldMilliseconds = (int)_hold.Value;
            _holdValue.Text = _settings.HoldMilliseconds + " ms";
            Persist();
        };

        _autostart = new CheckBox
        {
            Content = new TextBlock
            {
                Text = "Mit Windows starten",
                FontFamily = Theme.Inter,
                FontSize = 14.5,
                Foreground = Brushes.White,
                Margin = new Thickness(8, 0, 0, 0)
            },
            IsChecked = settings.Autostart,
            FontFamily = Theme.Inter,
            FontSize = 14.5,
            Foreground = Brushes.White,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 16, 0, 8),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _autostart.Checked += (_, _) => { _settings.Autostart = true; Autostart.Set(true, AppPaths.ExePath); Persist(); };
        _autostart.Unchecked += (_, _) => { _settings.Autostart = false; Autostart.Set(false, AppPaths.ExePath); Persist(); };

        _ffmpegStatus = BodyText(ffmpegStatus ?? "FFmpeg-Status unbekannt.");
        _ffmpegStatus.TextWrapping = TextWrapping.Wrap;
        _ffmpegStatus.Margin = new Thickness(0, 4, 0, 10);

        var choose = PillButton("Pfad wählen…", () =>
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
                _onChanged();
            }
        });

        var hint = BodyText("Bilder brauchen kein FFmpeg. Für Video und Audio legen Sie ffmpeg.exe neben Convy oder über „Pfad wählen“ ab.");
        hint.FontSize = 12.5;
        hint.Foreground = Theme.MuteBrush;
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new Thickness(0, 10, 0, 0);

        var footer = new TextBlock
        {
            Text = "Made by Gering Digital  ·  Version 0.1.0",
            FontFamily = Theme.Inter,
            FontSize = 12.5,
            Foreground = Theme.EstimateBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 16, 0, 0)
        };
        DockPanel.SetDock(footer, Dock.Bottom);

        var stack = new StackPanel();
        stack.Children.Add(Section("Haltezeit"));
        stack.Children.Add(BodyText("So lange die linke Maustaste auf einer Datei gehalten wird, bis das Menü erscheint."));
        var holdRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(_holdValue, Dock.Right);
        _holdValue.VerticalAlignment = VerticalAlignment.Center;
        _holdValue.Margin = new Thickness(12, 8, 0, 0);
        holdRow.Children.Add(_holdValue);
        holdRow.Children.Add(_hold);
        stack.Children.Add(holdRow);
        stack.Children.Add(_autostart);
        stack.Children.Add(Section("FFmpeg"));
        stack.Children.Add(_ffmpegStatus);
        stack.Children.Add(choose);
        stack.Children.Add(hint);

        Body.Children.Add(footer);
        Body.Children.Add(stack);
    }

    public void SetFfmpegStatus(string text) => _ffmpegStatus.Text = text;

    void Persist()
    {
        SettingsStore.Save(_dataDirectory, _settings);
        _onChanged();
    }

    static TextBlock Section(string text) => new()
    {
        Text = text,
        FontFamily = Theme.Inter,
        FontSize = 15,
        FontWeight = FontWeights.SemiBold,
        Foreground = Theme.LilacBorderBrush,
        Margin = new Thickness(0, 4, 0, 4)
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

    static Button PillButton(string text, Action click)
    {
        var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
        Theme.StyleFlatButton(b, accent: true);
        b.Click += (_, _) => click();
        return b;
    }
}
