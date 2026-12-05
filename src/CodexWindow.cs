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
    internal enum ForegroundRole { Other, Codex, Viewer, ShellPopup }

    private const int RootWindow = 2;
    private const uint NextWindow = 2;
    private const uint OwnerWindow = 4;
    private const int ExtendedStyle = -20;
    private const int ToolWindow = 0x00000080;
    private const int AppWindow = 0x00040000;
    private const int NoActivate = 0x08000000;
    private const int Cloaked = 14;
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
    private ForegroundRole foregroundRole;
    private bool followingCodex;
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
            if (GetWindow(hwnd, OwnerWindow) != IntPtr.Zero || !IsWindowVisible(hwnd)) return true;
            string windowClass = WindowClass(hwnd);
            if (!IsElectronWindow(windowClass) || ReadAppWindowRole(hwnd, windowClass) != ForegroundRole.Codex) return true;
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
        if (foreground != lastForeground)
        {
            lastForeground = foreground;
            foregroundRole = ReadForegroundRole(foreground);
            followingCodex = ContinuesFollowing(foregroundRole, followingCodex);
        }
        if (foregroundRole == ForegroundRole.Codex)
        {
            if (overlayHadFocus) collapse();
            target = foreground;
        }
        overlayHadFocus = overlay.IsVisible && foregroundRole == ForegroundRole.Viewer;

        if (!followingCodex || !IsPresent(target) ||
            (foregroundRole != ForegroundRole.Codex && !IsFrontmostApplication(target, ownPid)) || !Anchor())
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

    internal static bool ContinuesFollowing(ForegroundRole role, bool following)
    {
        return role == ForegroundRole.Codex || (role != ForegroundRole.Other && following);
    }

    private ForegroundRole ReadForegroundRole(IntPtr hwnd)
    {
        // The foreground can briefly be empty while Windows hands focus to a popup.
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd)) return ForegroundRole.ShellPopup;
        if (ProcessId(hwnd) == ownPid) return ForegroundRole.Viewer;
        var role = ReadAppWindowRole(hwnd);
        // Some shell-hosted popups have a generic foreground class. Check the actual flyout as well.
        if (role == ForegroundRole.Other && !IsApplicationStyle(GetWindowLong(hwnd, ExtendedStyle)) &&
            (IsPresent(FindWindow("TopLevelWindowForOverflowXamlIsland", null)) ||
             IsPresent(FindWindow("NotifyIconOverflowWindow", null))))
            return ForegroundRole.ShellPopup;
        return role;
    }

    internal static bool IsFrontmostApplication(IntPtr target, uint viewerPid)
    {
        Rect targetBounds;
        if (!GetWindowRect(target, out targetBounds)) return false;
        // Walk the Z order. Other monitors and shell or tool windows do not cover this application.
        IntPtr hwnd = GetTopWindow(IntPtr.Zero);
        for (var remaining = 512; hwnd != IntPtr.Zero && remaining > 0; remaining--, hwnd = GetWindow(hwnd, NextWindow))
        {
            if (hwnd == target) return true;
            if (ProcessId(hwnd) == viewerPid || !IsPresent(hwnd) || GetWindow(hwnd, OwnerWindow) != IntPtr.Zero ||
                !IsApplicationStyle(GetWindowLong(hwnd, ExtendedStyle))) continue;
            Rect bounds;
            if (!GetWindowRect(hwnd, out bounds) || !targetBounds.Intersects(bounds)) continue;
            string windowClass = WindowClass(hwnd);
            if (!IsDesktopSurface(windowClass) && ReadAppWindowRole(hwnd, windowClass) != ForegroundRole.ShellPopup)
                return false;
        }
        return false;
    }

    private static bool IsPresent(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
        int cloaked;
        return DwmGetWindowAttribute(hwnd, Cloaked, out cloaked, sizeof(int)) != 0 || cloaked == 0;
    }

    internal static bool IsApplicationStyle(int style)
    {
        return (style & AppWindow) != 0 || (style & (ToolWindow | NoActivate)) == 0;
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

    private static string WindowClass(IntPtr hwnd)
    {
        var name = new StringBuilder(100);
        GetClassName(hwnd, name, name.Capacity);
        return name.ToString();
    }

    private static ForegroundRole ReadAppWindowRole(IntPtr hwnd, string windowClass = null)
    {
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd)) return ForegroundRole.Other;
        windowClass = windowClass ?? WindowClass(hwnd);
        try
        {
            using (var process = Process.GetProcessById((int)ProcessId(hwnd)))
                return ClassifyAppWindow(windowClass, process.ProcessName);
        }
        catch (ArgumentException) { return ForegroundRole.Other; }
        catch (InvalidOperationException) { return ForegroundRole.Other; }
        catch (System.ComponentModel.Win32Exception) { return ForegroundRole.Other; }
    }

    internal static ForegroundRole ClassifyAppWindow(string windowClass, string processName)
    {
        if (IsElectronWindow(windowClass) &&
            (string.Equals(processName, "Codex", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(processName, "ChatGPT", StringComparison.OrdinalIgnoreCase)))
            return ForegroundRole.Codex;
        if (IsDesktopSurface(windowClass)) return ForegroundRole.Other;
        if (string.Equals(processName, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(processName, "ShellHost", StringComparison.OrdinalIgnoreCase))
            return ForegroundRole.ShellPopup;
        if (string.Equals(processName, "explorer", StringComparison.OrdinalIgnoreCase) &&
            windowClass != "CabinetWClass" && windowClass != "ExploreWClass" &&
            windowClass != "ShellTabWindowClass" && windowClass != "#32770")
            return ForegroundRole.ShellPopup;
        return ForegroundRole.Other;
    }

    private static bool IsElectronWindow(string name)
    {
        return name.StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal);
    }

    private static bool IsDesktopSurface(string name)
    {
        return name == "Progman" || name == "WorkerW" || name == "MultitaskingViewFrame";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public bool Intersects(Rect other)
        {
            return Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    private delegate bool EnumWindowsCallback(IntPtr hwnd, IntPtr state);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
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
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
