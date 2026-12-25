// The tray icon and its menu. It is there as long as the app runs.
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WeWallpaper;

internal sealed class Tray : IDisposable
{
    private readonly NotifyIcon icon = new();

    public Tray(Controller controller, Action openWindow, Action exit)
    {
        ToolStripMenuItem on = new(Texts.Get("trayOn"), null, (sender, click) => controller.Toggle());
        ContextMenuStrip menu = new();
        menu.Items.Add(on);
        menu.Items.Add(Texts.Get("trayNext"), null, (sender, click) => controller.UseNext());
        menu.Items.Add(Texts.Get("trayOpen"), null, (sender, click) => openWindow());
        menu.Items.Add(Texts.Get("trayExit"), null, (sender, click) => exit());
        menu.Opening += (sender, opening) =>
        {
            on.Checked = controller.Settings.On;
            on.ShortcutKeyDisplayString = controller.Settings.Hotkey;
        };

        icon.Icon = LoadIcon();
        icon.Text = "WeWallpaper";
        icon.ContextMenuStrip = menu;
        icon.MouseClick += (sender, click) =>
        {
            if (click.Button == MouseButtons.Left) openWindow();
        };
        icon.Visible = true;
        controller.ProblemFound += problem => icon.ShowBalloonTip(5000, "WeWallpaper", problem, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        icon.Dispose();
    }

    private static Icon LoadIcon()
    {
        Uri file = new("/WeWallpaper;component/WeWallpaper.ico", UriKind.Relative);
        using Stream stream = System.Windows.Application.GetResourceStream(file).Stream;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
