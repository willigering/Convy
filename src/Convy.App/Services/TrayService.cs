using System.Windows;
using Convy.App.Infrastructure;
using WinForms = System.Windows.Forms;

namespace Convy.App.Services;

internal sealed class TrayService : IDisposable
{
    readonly WinForms.NotifyIcon _icon;
    readonly WinForms.ToolStripMenuItem _pauseItem;

    readonly WinForms.ToolStripMenuItem _updateItem;
    readonly WinForms.ToolStripMenuItem _cancelItem;
    Action? _cancelAction;
    string? _busyText;
    Action? _updateAction;

    public Action? CheckUpdates { get; set; }
    public Action? TestFile { get; set; }
    public Action? OpenSettings { get; set; }
    public Action? Quit { get; set; }
    public Func<bool>? IsPaused { get; set; }
    public Action? TogglePause { get; set; }

    public TrayService()
    {
        _icon = new WinForms.NotifyIcon
        {
            Text = "Convy",
            Visible = false
        };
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

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Convy testen (Datei wählen)", null, (_, _) => TestFile?.Invoke());
        menu.Items.Add("Einstellungen", null, (_, _) => OpenSettings?.Invoke());
        _cancelItem = new WinForms.ToolStripMenuItem("Umwandlung abbrechen") { Visible = false };
        _cancelItem.Click += (_, _) => _cancelAction?.Invoke();
        menu.Items.Add(_cancelItem);
        _updateItem = new WinForms.ToolStripMenuItem("Update installieren") { Visible = false };
        _updateItem.Click += (_, _) => _updateAction?.Invoke();
        menu.Items.Add(_updateItem);
        menu.Items.Add("Nach Updates suchen", null, (_, _) => CheckUpdates?.Invoke());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        _pauseItem = new WinForms.ToolStripMenuItem("Pausieren");
        _pauseItem.Click += (_, _) => TogglePause?.Invoke();
        menu.Items.Add(_pauseItem);
        menu.Items.Add("Beenden", null, (_, _) => Quit?.Invoke());
        menu.Opening += (_, _) => RefreshPauseText();
        _icon.ContextMenuStrip = menu;
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) menu.Show(WinForms.Control.MousePosition);
        };
    }

    public void Show() => _icon.Visible = true;

    /// <summary>Zeigt oder versteckt den Menüpunkt für ein bereitstehendes Update.</summary>
    public void SetUpdateItem(string? text, Action? action)
    {
        _updateAction = action;
        _updateItem.Text = text ?? "";
        _updateItem.Visible = text is not null;
    }

    public void Notify(string title, string text, Action? onClick = null)
    {
        try
        {
            void Handler(object? s, EventArgs e)
            {
                _icon.BalloonTipClicked -= Handler;
                onClick?.Invoke();
            }
            if (onClick is not null) _icon.BalloonTipClicked += Handler;
            _icon.ShowBalloonTip(5000, title, text, WinForms.ToolTipIcon.Info);
        }
        catch (Exception ex) { Log.Error("Benachrichtigung fehlgeschlagen.", ex); }
    }

    public void RefreshPauseText()
    {
        var paused = IsPaused?.Invoke() == true;
        _pauseItem.Text = paused ? "Fortsetzen" : "Pausieren";
        _icon.Text = _busyText ?? (paused ? "Convy – pausiert" : "Convy");
    }

    /// <summary>Fortschritt nur als Tooltip am Symbol (kein Fenster, kein Ladebalken).</summary>
    public void SetBusy(string? text, Action? cancel)
    {
        _cancelAction = cancel;
        _cancelItem.Visible = cancel is not null;
        _busyText = text is null ? null : (text.Length > 63 ? text[..62] + "…" : text);
        RefreshPauseText();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
