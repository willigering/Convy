using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using Convy.App.Infrastructure;
using Convy.App.Native;
using WinForms = System.Windows.Forms;

namespace Convy.App.Services;

internal sealed class TrayService : IDisposable
{
    readonly WinForms.NotifyIcon _icon;
    readonly HwndSource _host;
    ContextMenu? _menu;
    Action? _cancelAction;
    string? _busyText;
    Action? _updateAction;
    string? _updateText;
    Action? _notificationAction;

    public Action? CheckUpdates { get; set; }
    public Action? TestFile { get; set; }
    public Action? OpenSettings { get; set; }
    public Action? Quit { get; set; }
    public Func<bool>? IsPaused { get; set; }
    public Action? TogglePause { get; set; }

    public TrayService()
    {
        _host = new HwndSource(new HwndSourceParameters("ConvyTrayHost")
        {
            WindowStyle = unchecked((int)0x80000000),
            ExtendedWindowStyle = NativeMethods.WS_EX_TOOLWINDOW,
            Width = 0, Height = 0, PositionX = -32000, PositionY = -32000
        });
        _icon = new WinForms.NotifyIcon { Text = "Convy", Visible = false };
        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/convy.ico"));
            if (res is not null)
            {
                using var s = res.Stream;
                _icon.Icon = new System.Drawing.Icon(s, WinForms.SystemInformation.SmallIconSize);
            }
        }
        catch (Exception ex) { Log.Error("Tray-Symbol konnte nicht geladen werden.", ex); }
        // Use the same WPF theme as the settings, rather than a separate WinForms menu.
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button is WinForms.MouseButtons.Left or WinForms.MouseButtons.Right)
                Application.Current.Dispatcher.BeginInvoke(ShowMenu);
        };
        _icon.BalloonTipClicked += (_, _) =>
        {
            var action = _notificationAction;
            _notificationAction = null;
            action?.Invoke();
        };
    }

    public ContextMenu CreateMenu()
    {
        var menu = new ContextMenu();
        var status = _busyText ?? (IsPaused?.Invoke() == true ? "Pausiert" : "Bereit · Datei gedrückt halten");
        menu.Items.Add(new MenuItem { Header = "Convy", IsEnabled = false, FontWeight = FontWeights.SemiBold });
        menu.Items.Add(new MenuItem { Header = status, IsEnabled = false, FontSize = 11 });
        menu.Items.Add(new Separator());
        Add("Datei umwandeln …", "\uE8E5", () => TestFile?.Invoke());
        Add("Einstellungen", "\uE713", () => OpenSettings?.Invoke());
        if (_cancelAction is not null) Add("Umwandlung abbrechen", "\uE711", () => _cancelAction?.Invoke());
        if (_updateText is not null) Add(_updateText, "\uE777", () => _updateAction?.Invoke());
        Add("Nach Updates suchen", "\uE895", () => CheckUpdates?.Invoke());
        menu.Items.Add(new Separator());
        Add(IsPaused?.Invoke() == true ? "Fortsetzen" : "Pausieren", "\uE769", () => TogglePause?.Invoke());
        Add("Beenden", "\uE7E8", () => Quit?.Invoke());
        return menu;

        void Add(string text, string glyph, Action action)
        {
            var item = new MenuItem
            {
                Header = text,
                Icon = new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 14 }
            };
            item.Click += (_, _) =>
            {
                menu.IsOpen = false;
                // Close the popup and release capture before a file picker or modal dialog opens.
                Application.Current.Dispatcher.BeginInvoke(action);
            };
            menu.Items.Add(item);
        }
    }

    void ShowMenu()
    {
        if (_menu is { IsOpen: true }) _menu.IsOpen = false;
        RefreshPauseText();
        NativeMethods.SetForegroundWindow(_host.Handle);
        _menu = CreateMenu();
        _menu.Placement = PlacementMode.MousePoint;
        _menu.IsOpen = true;
    }

    public void Show() => _icon.Visible = true;

    public void SetUpdateItem(string? text, Action? action)
    {
        _updateAction = action;
        _updateText = text;
    }

    public void Notify(string title, string text, Action? onClick = null)
    {
        try
        {
            _notificationAction = onClick;
            _icon.ShowBalloonTip(5000, title, text, WinForms.ToolTipIcon.Info);
        }
        catch (Exception ex) { Log.Error("Benachrichtigung fehlgeschlagen.", ex); }
    }

    public void RefreshPauseText()
    {
        _icon.Text = _busyText ?? (IsPaused?.Invoke() == true ? "Convy – pausiert" : "Convy – bereit");
    }

    public void SetBusy(string? text, Action? cancel)
    {
        _cancelAction = cancel;
        _busyText = text is null ? null : (text.Length > 63 ? text[..62] + "…" : text);
        RefreshPauseText();
    }

    public void Dispose()
    {
        if (_menu is not null) _menu.IsOpen = false;
        _icon.Visible = false;
        var icon = _icon.Icon;
        _icon.Dispose();
        icon?.Dispose();
        _host.Dispose();
    }
}
