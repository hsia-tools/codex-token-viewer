using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

internal sealed class CodexWindow
{
    private const int RootWindow = 2;
    private const uint OwnerWindow = 4;
    private const uint KeepSizeOrderAndFocus = 0x0001 | 0x0004 | 0x0010 | 0x0200;
    private readonly Window overlay;
    private readonly FrameworkElement band;
    private readonly FrameworkElement details;
    private readonly Grid layout;
    private readonly OverlayPosition position;
    private readonly Action collapse;
    private readonly DispatcherTimer timer;
    private readonly uint ownPid;
    private IntPtr lastForeground;
    private IntPtr target;
    private bool foregroundIsCodex;
    private bool overlayHadFocus;
    private bool dragging;
    private Point offset;
    private Point effectiveOffset;
    private Point dragOffset;

    public CodexWindow(Window overlay, FrameworkElement band, FrameworkElement details, Thumb handle,
        OverlayPosition position, Action collapse)
    {
        this.overlay = overlay;
        this.band = band;
        this.details = details;
        layout = (Grid)overlay.Content;
        this.collapse = collapse;
        this.position = position;
        offset = position.Load();
        handle.DragStarted += BeginDrag;
        handle.DragDelta += MoveDrag;
        handle.DragCompleted += EndDrag;
        handle.KeyDown += Nudge;
        using (var process = Process.GetCurrentProcess()) ownPid = (uint)process.Id;
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += delegate { Sync(); };
        overlay.SizeChanged += delegate { if (overlay.IsVisible) Anchor(); };
        overlay.Closed += delegate { timer.Stop(); };
    }

    public void Start() { timer.Start(); }

    public static bool HasOpenDesktop()
    {
        bool found = false;
        EnumWindows(delegate(IntPtr hwnd, IntPtr state) {
            if (GetWindow(hwnd, OwnerWindow) != IntPtr.Zero || !IsCodexDesktop(hwnd)) return true;
            found = true;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    public void ResetPosition()
    {
        offset = new Point();
        Anchor();
        position.Save(offset);
    }

    private void BeginDrag(object sender, DragStartedEventArgs e)
    {
        dragging = true;
        dragOffset = effectiveOffset;
    }

    private void MoveDrag(object sender, DragDeltaEventArgs e)
    {
        if (!dragging) return;
        // Thumb's delta is measured from the grab point in the moving handle's coordinates.
        offset = effectiveOffset + new Vector(e.HorizontalChange, e.VerticalChange);
        Anchor();
    }

    private void EndDrag(object sender, DragCompletedEventArgs e)
    {
        if (!dragging) return;
        dragging = false;
        offset = e.Canceled ? dragOffset : effectiveOffset;
        Anchor();
        if (!e.Canceled) position.Save(offset);
    }

    private void Nudge(object sender, KeyEventArgs e)
    {
        const int step = 10;
        var change = new Vector();
        switch (e.Key)
        {
            case Key.Left: change.X = -step; break;
            case Key.Right: change.X = step; break;
            case Key.Up: change.Y = -step; break;
            case Key.Down: change.Y = step; break;
            default: return;
        }
        offset = effectiveOffset + change;
        if (Anchor()) { offset = effectiveOffset; position.Save(offset); }
        e.Handled = true;
    }

    private void Sync()
    {
        var foreground = GetAncestor(GetForegroundWindow(), RootWindow);
        bool interacting = foreground != IntPtr.Zero && ProcessId(foreground) == ownPid;
        if (foreground != lastForeground)
        {
            lastForeground = foreground;
            foregroundIsCodex = IsCodexDesktop(foreground);
        }
        if (foregroundIsCodex)
        {
            if (overlayHadFocus) collapse();
            target = foreground;
        }
        overlayHadFocus = interacting;

        if ((!foregroundIsCodex && !interacting) || !IsWindowVisible(target) || IsIconic(target) || !Anchor())
        {
            if (overlay.IsVisible) { collapse(); overlay.Hide(); }
            return;
        }
        if (!overlay.IsVisible)
        {
            overlay.Show();
            Anchor();
        }
    }

    private bool Anchor()
    {
        Rect client;
        var origin = new NativePoint();
        if (!GetClientRect(target, out client) || !ClientToScreen(target, ref origin)) return false;
        double scale = GetDpiForWindow(target) / 96.0;
        if (scale <= 0) scale = 1;
        var viewport = new Size(client.Right / scale, client.Bottom / scale);
        var barSize = new Size(band.Width, band.Height);
        double widthLimit = Math.Max(viewport.Width, barSize.Width);
        if (Math.Abs(overlay.MaxWidth - widthLimit) > 0.5) overlay.MaxWidth = widthLimit;
        if (Math.Abs(overlay.Width - barSize.Width) > 0.5) overlay.Width = barSize.Width;
        var placement = OverlayPlacement.Calculate(viewport, barSize,
            new Size(barSize.Width, overlay.ActualHeight), offset, details.Visibility == Visibility.Visible);
        effectiveOffset = placement.EffectiveOffset;
        if (Math.Abs(overlay.MaxHeight - placement.HeightLimit) > 0.5) overlay.MaxHeight = placement.HeightLimit;
        if (Math.Abs(band.Margin.Left - placement.BandInset) > 0.25) band.Margin = new Thickness(placement.BandInset, 0, 0, 0);
        int bandRow = placement.DetailsAbove ? 1 : 0;
        if (Grid.GetRow(band) != bandRow)
        {
            layout.RowDefinitions[bandRow].Height = GridLength.Auto;
            layout.RowDefinitions[1 - bandRow].Height = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(band, bandRow);
            Grid.SetRow(details, 1 - bandRow);
            details.Margin = placement.DetailsAbove ? new Thickness(0, 0, 0, 6) : new Thickness(0, 6, 0, 0);
        }

        int left = origin.X + (int)Math.Round(placement.Left * scale);
        int top = origin.Y + (int)Math.Round(placement.Top * scale);

        IntPtr hwnd = new WindowInteropHelper(overlay).EnsureHandle();
        Rect previous;
        if (!GetWindowRect(hwnd, out previous) || left != previous.Left || top != previous.Top)
            SetWindowPos(hwnd, IntPtr.Zero, left, top, 0, 0, KeepSizeOrderAndFocus);
        return true;
    }

    private static uint ProcessId(IntPtr hwnd)
    {
        uint id;
        GetWindowThreadProcessId(hwnd, out id);
        return id;
    }

    private static bool IsCodexDesktop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd)) return false;
        var windowClass = new StringBuilder(100);
        GetClassName(hwnd, windowClass, windowClass.Capacity);
        if (!windowClass.ToString().StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal)) return false;
        try
        {
            using (var process = Process.GetProcessById((int)ProcessId(hwnd)))
                return process.ProcessName.Equals("Codex", StringComparison.OrdinalIgnoreCase) ||
                    process.ProcessName.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    private delegate bool EnumWindowsCallback(IntPtr hwnd, IntPtr state);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr state);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref NativePoint point);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
}
