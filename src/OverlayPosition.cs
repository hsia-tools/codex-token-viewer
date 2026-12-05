using System;
using System.IO;
using System.Windows;

internal sealed class OverlayPosition
{
    private readonly string path;

    public OverlayPosition() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexTokenViewer", "position.json")) { }

    internal OverlayPosition(string path) { this.path = path; }

    public Point Load()
    {
        try
        {
            var data = Data.Parse(File.ReadAllText(path));
            return new Point(Offset(data.Number("x")), Offset(data.Number("y")));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        return new Point();
    }

    public void Save(Point point)
    {
        string temporary = path + ".new";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temporary, Data.Encode(new { x = point.X, y = point.Y }));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static double Offset(double? value)
    {
        double offset = value.GetValueOrDefault();
        return double.IsInfinity(offset) || double.IsNaN(offset) ? 0 : Math.Max(-12000, Math.Min(12000, offset));
    }
}

internal struct OverlayPlacement
{
    public double Left, Top, BandInset, HeightLimit;
    public Point EffectiveOffset;
    public bool DetailsAbove;

    public static OverlayPlacement Calculate(Size viewport, Size band, Size overlay, Point offset, bool expanded)
    {
        const double menuTop = 2;
        double center = Clamp(viewport.Width / 2 + offset.X, band.Width / 2, viewport.Width - band.Width / 2);
        double barTop = Clamp(menuTop + offset.Y, 0, viewport.Height - band.Height);
        double left = Clamp(center - overlay.Width / 2, 0, viewport.Width - overlay.Width);
        double below = Math.Max(0, viewport.Height - barTop - band.Height - 4);
        double above = Math.Max(0, barTop - 4);
        bool detailsAbove = expanded && below < Math.Min(340, above);
        double heightLimit = band.Height + (detailsAbove ? above : below);
        double rise = detailsAbove ? Math.Max(0, Math.Min(overlay.Height, heightLimit) - band.Height) : 0;
        return new OverlayPlacement {
            Left = left, Top = barTop - rise, BandInset = Math.Max(0, center - left - band.Width / 2),
            HeightLimit = heightLimit, DetailsAbove = detailsAbove,
            EffectiveOffset = new Point(center - viewport.Width / 2, barTop - menuTop)
        };
    }

    private static double Clamp(double value, double min, double max) { return Math.Max(min, Math.Min(value, max)); }
}
