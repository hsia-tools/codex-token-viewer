using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

internal enum TrayMenuAction { Recenter, Startup, Quit }

internal sealed class TrayMenuRenderer : Forms.ToolStripRenderer
{
    private readonly Color surface, border, text, icon, hover, enabledFill, check;

    public TrayMenuRenderer(bool light)
    {
        // Calm Surface (Plan C) palette — Warm Stone Dark / Warm Paper Light
        surface = Ink(light ? "#FCFBF9" : "#201F1D");
        border = Ink(light ? "#DFDBD2" : "#363430");
        text = Ink(light ? "#23211E" : "#F2EFEA");
        icon = Ink(light ? "#5E5952" : "#A9A49D");
        hover = Ink(light ? "#EFECE5" : "#2E2C29");
        enabledFill = Ink(light ? "#13785E" : "#82D6B5");
        check = Ink(light ? "#FFFFFF" : "#182620");
    }

    protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
    {
        using (var brush = new SolidBrush(surface)) e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
    {
        float scale = e.ToolStrip.DeviceDpi / 96f;
        var bounds = new RectangleF(.5f, .5f, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        using (var outline = Rounded(bounds, 11 * scale))
        using (var pen = new Pen(border))
        {
            var smoothing = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(pen, outline);
            e.Graphics.SmoothingMode = smoothing;
        }
    }

    protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
    {
        float scale = e.ToolStrip.DeviceDpi / 96f;
        var graphics = e.Graphics;
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (e.Item.Selected || e.Item.Pressed)
        {
            var row = new RectangleF(4 * scale, 1.5f * scale, e.Item.Width - 8 * scale, e.Item.Height - 3 * scale);
            using (var outline = Rounded(row, 7 * scale))
            using (var brush = new SolidBrush(hover))
            {
                graphics.FillPath(brush, outline);
            }
        }
        var item = e.Item as Forms.ToolStripMenuItem;
        if (item != null && item.Tag is TrayMenuAction)
        {
            graphics.TranslateTransform(6 * scale, (e.Item.Height - 16 * scale) / 2);
            graphics.ScaleTransform(scale, scale);
            DrawIcon(graphics, item);
        }
        graphics.Restore(state);
    }

    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
    {
        float scale = e.ToolStrip.DeviceDpi / 96f;
        using (var pen = new Pen(border))
            e.Graphics.DrawLine(pen, 29 * scale, e.Item.Height / 2, e.Item.Width - 9 * scale, e.Item.Height / 2);
    }

    // The row background paints the glyph in the space reserved by the native check margin.
    protected override void OnRenderImageMargin(Forms.ToolStripRenderEventArgs e) { }
    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e) { }

    private void DrawIcon(Graphics graphics, Forms.ToolStripMenuItem item)
    {
        using (var pen = new Pen(icon, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            switch ((TrayMenuAction)item.Tag)
            {
                case TrayMenuAction.Recenter:
                    graphics.DrawLines(pen, new[] { new Point(2, 6), new Point(2, 2), new Point(6, 2) });
                    graphics.DrawLines(pen, new[] { new Point(10, 2), new Point(14, 2), new Point(14, 6) });
                    graphics.DrawLines(pen, new[] { new Point(14, 10), new Point(14, 14), new Point(10, 14) });
                    graphics.DrawLines(pen, new[] { new Point(6, 14), new Point(2, 14), new Point(2, 10) });
                    graphics.DrawLine(pen, 6, 8, 10, 8);
                    graphics.DrawLine(pen, 8, 6, 8, 10);
                    break;
                case TrayMenuAction.Startup:
                    using (var box = Rounded(new RectangleF(1.5f, 1.5f, 13, 13), 3))
                    {
                        if (item.Checked)
                        {
                            using (var fill = new SolidBrush(enabledFill)) graphics.FillPath(fill, box);
                            pen.Color = check;
                            graphics.DrawLines(pen, new[] { new Point(4, 8), new Point(7, 11), new Point(12, 5) });
                        }
                        else graphics.DrawPath(pen, box);
                    }
                    break;
                case TrayMenuAction.Quit:
                    graphics.DrawLines(pen, new[] { new Point(7, 2), new Point(2, 2), new Point(2, 14), new Point(7, 14) });
                    graphics.DrawLine(pen, 6, 8, 14, 8);
                    graphics.DrawLines(pen, new[] { new Point(11, 5), new Point(14, 8), new Point(11, 11) });
                    break;
            }
        }
    }

    internal static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = System.Math.Min(radius * 2, System.Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0) return path;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Color Ink(string hex) { return ColorTranslator.FromHtml(hex); }
}
