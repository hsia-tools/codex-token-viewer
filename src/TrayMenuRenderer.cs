using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

internal enum TrayMenuAction { Recenter, Startup, Quit }

internal sealed class TrayMenuRenderer : Forms.ToolStripRenderer
{
    private readonly Color surface, border, text, icon, hover, focus, enabledFill, check;

    public TrayMenuRenderer(bool light)
    {
        surface = Ink(light ? "#F8FAFC" : "#151F2F");
        border = Ink(light ? "#CDD6E1" : "#2D4057");
        text = Ink(light ? "#263344" : "#F0F6FF");
        icon = Ink(light ? "#4C5E70" : "#C1CEDD");
        hover = Ink(light ? "#E7F1F8" : "#23384E");
        focus = Ink(light ? "#155B76" : "#76C9FF");
        enabledFill = Ink(light ? "#057A60" : "#71E0BC");
        check = Ink(light ? "#FFFFFF" : "#132A26");
    }

    protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
    {
        using (var brush = new SolidBrush(surface)) e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
    {
        float scale = e.ToolStrip.DeviceDpi / 96f;
        var bounds = new RectangleF(.5f, .5f, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        using (var outline = Rounded(bounds, 9 * scale))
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
            var row = new RectangleF(3 * scale, 1, e.Item.Width - 6 * scale, e.Item.Height - 2);
            using (var outline = Rounded(row, 6 * scale))
            using (var brush = new SolidBrush(hover))
            using (var pen = new Pen(focus))
            {
                graphics.FillPath(brush, outline);
                graphics.DrawPath(pen, outline);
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
