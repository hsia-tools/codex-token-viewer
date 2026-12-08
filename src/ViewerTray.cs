using System;
using System.Drawing;
using System.Reflection;
using Forms = System.Windows.Forms;

internal sealed class ViewerTray : IDisposable
{
    private const string Title = "Codex Token Viewer";
    private readonly StartupRegistration startup;
    private readonly Icon icon;
    private readonly Forms.NotifyIcon notification;
    private readonly Forms.ContextMenuStrip menu;
    private readonly Forms.ToolStripMenuItem recenterItem;
    private readonly Forms.ToolStripMenuItem startupItem;
    private readonly Forms.ToolStripMenuItem quitItem;
    private readonly Forms.ToolStripRenderer lightMenu = new TrayMenuRenderer(true);
    private readonly Forms.ToolStripRenderer darkMenu = new TrayMenuRenderer(false);
    private readonly Forms.ToolStripRenderer systemMenu = new Forms.ToolStripSystemRenderer();
    private UiStrings words;
    private string theme;

    public ViewerTray(StartupRegistration startup, Action quit)
    {
        this.startup = startup;
        words = UiStrings.FromLocale(null);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TrayIcon.ico"))
            icon = new Icon(stream, Forms.SystemInformation.SmallIconSize);

        recenterItem = new Forms.ToolStripMenuItem { Tag = TrayMenuAction.Recenter };
        recenterItem.Click += delegate {
            var handler = RecenterRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        };
        startupItem = new Forms.ToolStripMenuItem { Tag = TrayMenuAction.Startup };
        startupItem.Click += ToggleStartup;
        quitItem = new Forms.ToolStripMenuItem { Tag = TrayMenuAction.Quit };
        quitItem.Click += delegate { quit(); };
        menu = new Forms.ContextMenuStrip {
            ShowCheckMargin = true,
            ShowImageMargin = false,
            DropShadowEnabled = true
        };
        menu.Items.Add(recenterItem);
        menu.Items.Add(startupItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(quitItem);
        menu.Opening += delegate { PrepareMenu(); };
        menu.SizeChanged += delegate { UpdateShape(); };

        notification = new Forms.NotifyIcon { Icon = icon, Text = Title, ContextMenuStrip = menu };
    }

    public event EventHandler RecenterRequested;

    public void Show() { notification.Visible = true; }

    public void SetDesktopAppearance(UiStrings language, string preference)
    {
        words = language;
        theme = preference;
    }

    private void PrepareMenu()
    {
        var renderer = Forms.SystemInformation.HighContrast ? systemMenu :
            Viewer.UsesLightTheme(theme) ? lightMenu : darkMenu;
        if (menu.Renderer != renderer) menu.Renderer = renderer;
        int dpi = menu.DeviceDpi;
        var padding = new Forms.Padding(1, 5 * dpi / 96, 1, 5 * dpi / 96);
        recenterItem.Padding = startupItem.Padding = quitItem.Padding = padding;
        menu.MinimumSize = new Size(212 * dpi / 96, 0);
        UpdateMenu();
        menu.PerformLayout();
        UpdateShape();
    }

    private void UpdateShape()
    {
        if (!(menu.Renderer is TrayMenuRenderer) || menu.Width < 2 || menu.Height < 2)
        {
            menu.Region = null;
            return;
        }
        using (var outline = TrayMenuRenderer.Rounded(new Rectangle(0, 0, menu.Width, menu.Height), 11 * menu.DeviceDpi / 96f))
            menu.Region = new Region(outline);
    }

    private void UpdateMenu()
    {
        recenterItem.Text = words["Recenter"];
        startupItem.Text = words["StartWithWindows"];
        startupItem.Checked = startup.IsEnabled();
        quitItem.Text = words["QuitViewer"];
    }

    private void ToggleStartup(object sender, EventArgs e)
    {
        if (!startup.SetEnabled(!startup.IsEnabled()))
            Forms.MessageBox.Show(words["StartupUpdateFailed"], Title, Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Warning);
        UpdateMenu();
    }

    public void Dispose()
    {
        notification.Visible = false;
        notification.Dispose();
        menu.Dispose();
        icon.Dispose();
    }
}
