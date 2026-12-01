using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Convy.App.Services;

namespace Convy.App.Views;

internal sealed class ProgressWindow : GlassWindowBase
{
    readonly TextBlock _status;
    readonly TextBlock _file;
    readonly Border _barFill;
    readonly Border _barTrack;
    readonly Button _cancel;
    readonly CancellationTokenSource _cts = new();
    bool _finished;

    public CancellationToken Token => _cts.Token;
    public bool WasCancelled { get; private set; }

    public ProgressWindow(string fileName, string title = "Umwandlung") : base(title, 440, 250)
    {
        _file = new TextBlock
        {
            Text = fileName,
            FontFamily = Theme.Inter,
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 14)
        };
        _barFill = new Border
        {
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = Theme.LilacBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 40
        };
        _barTrack = new Border
        {
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(Color.FromArgb(0x66, 0x20, 0x18, 0x30)),
            Child = _barFill
        };
        _status = new TextBlock
        {
            Text = "Umwandlung läuft …",
            FontFamily = Theme.Inter,
            FontSize = 14,
            Foreground = Theme.EstimateBrush,
            Margin = new Thickness(0, 10, 0, 16)
        };
        _cancel = new Button { Content = "Abbrechen", HorizontalAlignment = HorizontalAlignment.Right };
        Theme.StyleFlatButton(_cancel, accent: false);
        _cancel.Click += (_, _) =>
        {
            if (_finished) { Close(); return; }
            WasCancelled = true;
            _cts.Cancel();
            _status.Text = "Wird abgebrochen …";
            _cancel.IsEnabled = false;
        };
        Closing += (_, e) =>
        {
            if (!_finished && !_cts.IsCancellationRequested)
            {
                WasCancelled = true;
                _cts.Cancel();
            }
        };

        var stack = new StackPanel();
        stack.Children.Add(_file);
        stack.Children.Add(_barTrack);
        stack.Children.Add(_status);
        stack.Children.Add(_cancel);
        Body.Children.Add(stack);
    }

    public void Report(ConversionProgress progress)
    {
        if (progress.Fraction is double f)
        {
            var w = Math.Max(10, _barTrack.ActualWidth > 1 ? _barTrack.ActualWidth : 360);
            _barFill.Width = Math.Clamp(f, 0, 1) * w;
        }
        if (!string.IsNullOrWhiteSpace(progress.Status))
            _status.Text = progress.Status;
        if (progress.Finished)
        {
            _finished = true;
            var w = Math.Max(10, _barTrack.ActualWidth > 1 ? _barTrack.ActualWidth : 360);
            _barFill.Width = w;
            _cancel.Content = "Schließen";
            _cancel.IsEnabled = true;
            Theme.StyleFlatButton(_cancel, accent: true);
        }
        if (progress.Failed && !string.IsNullOrWhiteSpace(progress.Error))
        {
            _finished = true;
            _status.Text = progress.Error;
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xB0, 0xB8));
            _cancel.Content = "Schließen";
            _cancel.IsEnabled = true;
        }
    }

    public void MarkFailed(string message)
        => Report(new ConversionProgress { Failed = true, Error = message, Status = message });

    public void MarkCancelled()
    {
        _finished = true;
        _status.Text = "Abgebrochen.";
        _cancel.Content = "Schließen";
        _cancel.IsEnabled = true;
    }
}
