using System.Windows;
using Convy.App.Infrastructure;
using WinForms = System.Windows.Forms;

namespace Convy.App.Services;

internal sealed class TrayService : IDisposable
{
    readonly WinForms.NotifyIcon _icon;
    readonly WinForms.ToolStripMenuItem _pauseItem;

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

    public void RefreshPauseText()
    {
        var paused = IsPaused?.Invoke() == true;
        _pauseItem.Text = paused ? "Fortsetzen" : "Pausieren";
        _icon.Text = paused ? "Convy – pausiert" : "Convy";
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
