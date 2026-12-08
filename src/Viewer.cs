using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Json = System.Collections.Generic.Dictionary<string, object>;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // App Server can return extended Windows paths for local session logs.
        AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
        AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
        bool first;
        using (var instance = new Mutex(true, @"Local\CodexTokenViewer.Overlay", out first))
        {
            if (!first) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var startup = new StartupRegistration();
            var position = new OverlayPosition();
            var quotaHistory = new AccountQuotaHistory();
            using (var tray = new ViewerTray(startup, app.Shutdown))
            {
                var lifecycle = new OverlayLifecycle(() => CreateOverlay(Option(args, "--codex"), Option(args, "--thread"), position, tray, quotaHistory));
                tray.RecenterRequested += delegate { lifecycle.Recenter(position); };
                var watcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                watcher.Tick += delegate { lifecycle.Sync(CodexWindow.HasOpenDesktop()); };
                app.Startup += delegate {
                    startup.Initialize();
                    tray.Show();
                    lifecycle.Sync(CodexWindow.HasOpenDesktop());
                    watcher.Start();
                };
                app.Exit += delegate { watcher.Stop(); };
                app.Run();
            }
        }
    }

    private static Window CreateOverlay(string executable, string threadId, OverlayPosition position, ViewerTray tray,
        AccountQuotaHistory quotaHistory)
    {
        using (var markup = Assembly.GetExecutingAssembly().GetManifestResourceStream("Viewer.xaml"))
        {
            var window = (Window)XamlReader.Load(markup);
            var viewer = new Viewer(window, executable, threadId, position, quotaHistory);
            viewer.DesktopAppearanceRead += tray.SetDesktopAppearance;
            window.DataContext = viewer;
            return window;
        }
    }

    private static string Option(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}

internal sealed class OverlayLifecycle
{
    private readonly Func<Window> createOverlay;
    private Window overlay;
    private bool codexOpen;

    public OverlayLifecycle(Func<Window> createOverlay) { this.createOverlay = createOverlay; }

    public void Recenter(OverlayPosition position)
    {
        var viewer = overlay == null ? null : overlay.DataContext as Viewer;
        if (viewer == null) position.Save(new Point());
        else viewer.Recenter();
    }

    public void Sync(bool open)
    {
        if (codexOpen == open) return;
        codexOpen = open;
        if (open)
        {
            overlay = createOverlay();
            overlay.Closed += delegate { overlay = null; };
        }
        else if (overlay != null) overlay.Close();
    }
}

internal sealed class Viewer : INotifyPropertyChanged
{
    private const string WindowsThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    // Calm Surface (Plan C) — Dark (Warm Stone) & Light (Warm Paper) palettes
    private static readonly SolidColorBrush DarkPanelSurface = Ink(32, 31, 29);         // #201F1D
    private static readonly SolidColorBrush LightPanelSurface = Ink(252, 251, 249);     // #FCFBF9
    private static readonly SolidColorBrush DarkHudSurface = Ink(242, 34, 32, 30);      // #F222201E
    private static readonly SolidColorBrush LightHudSurface = Ink(245, 252, 251, 249);  // #F5FCFBF9
    private static readonly SolidColorBrush DarkCardSurface = Ink(41, 39, 37);          // #292725
    private static readonly SolidColorBrush LightCardSurface = Ink(243, 241, 236);      // #F3F1EC
    private static readonly SolidColorBrush DarkSubtleSurface = Ink(36, 34, 32);        // #242220
    private static readonly SolidColorBrush LightSubtleSurface = Ink(247, 245, 241);    // #F7F5F1
    private static readonly SolidColorBrush DarkSegTrackSurface = Ink(24, 23, 21);      // #181715
    private static readonly SolidColorBrush LightSegTrackSurface = Ink(234, 231, 224);  // #EAE7E0
    private static readonly SolidColorBrush DarkSegActiveSurface = Ink(48, 46, 43);     // #302E2B
    private static readonly SolidColorBrush LightSegActiveSurface = Ink(255, 255, 255); // #FFFFFF
    private static readonly SolidColorBrush DarkHoverSurface = Ink(24, 255, 248, 240);  // subtle warm hover
    private static readonly SolidColorBrush LightHoverSurface = Ink(16, 40, 35, 30);    // subtle warm hover
    private static readonly SolidColorBrush DarkActivePillSurface = Ink(36, 130, 214, 181);
    private static readonly SolidColorBrush LightActivePillSurface = Ink(26, 19, 120, 94);
    private static readonly SolidColorBrush DarkOuterBorder = Ink(54, 52, 48);          // #363430
    private static readonly SolidColorBrush LightOuterBorder = Ink(223, 219, 210);      // #DFDBD2
    private static readonly SolidColorBrush DarkSubtleBorder = Ink(46, 44, 40);         // #2E2C28
    private static readonly SolidColorBrush LightSubtleBorder = Ink(236, 232, 224);     // #ECE8E0
    private static readonly SolidColorBrush DarkTrackSurface = Ink(58, 56, 52);         // #3A3834
    private static readonly SolidColorBrush LightTrackSurface = Ink(226, 223, 215);     // #E2DFD7
    private static readonly SolidColorBrush LightGripInk = Ink(94, 89, 82);             // #5E5952
    private static readonly SolidColorBrush DarkGripInk = Ink(169, 164, 157);           // #A9A49D
    private static readonly SolidColorBrush LightMutedInk = Ink(132, 126, 117);         // #847E75
    private static readonly SolidColorBrush DarkMutedInk = Ink(126, 121, 114);          // #7E7972
    private static readonly SolidColorBrush LightTokenInk = Ink(35, 33, 30);            // #23211E
    private static readonly SolidColorBrush DarkTokenInk = Ink(242, 239, 234);          // #F2EFEA
    private static readonly SolidColorBrush LightAccentInk = Ink(19, 120, 94);          // #13785E
    private static readonly SolidColorBrush DarkAccentInk = Ink(130, 214, 181);         // #82D6B5
    private static readonly SolidColorBrush LightAccentSoft = Ink(26, 19, 120, 94);
    private static readonly SolidColorBrush DarkAccentSoft = Ink(36, 130, 214, 181);
    private static readonly Color LightCacheTint = Color.FromRgb(26, 119, 110);         // #1A776E
    private static readonly Color DarkCacheTint = Color.FromRgb(124, 207, 197);         // #7CCFC5
    private static readonly SolidColorBrush LightSpeedInk = Ink(34, 102, 141);          // #22668D
    private static readonly SolidColorBrush DarkSpeedInk = Ink(142, 199, 232);          // #8EC7E8
    private static readonly SolidColorBrush LightInfoSoft = Ink(26, 34, 102, 141);
    private static readonly SolidColorBrush DarkInfoSoft = Ink(36, 142, 199, 232);
    private static readonly SolidColorBrush LightWarnInk = Ink(168, 93, 21);            // #A85D15
    private static readonly SolidColorBrush DarkWarnInk = Ink(232, 186, 109);           // #E8BA6D
    private static readonly SolidColorBrush LightWarnSoft = Ink(28, 168, 93, 21);
    private static readonly SolidColorBrush DarkWarnSoft = Ink(38, 232, 186, 109);
    private static readonly SolidColorBrush LightDangerInk = Ink(178, 58, 75);          // #B23A4B
    private static readonly SolidColorBrush DarkDangerInk = Ink(232, 130, 143);         // #E8828F
    private readonly CodexWindow placement;
    private readonly ToggleButton summary;
    private readonly ToggleButton tokenMetric;
    private readonly FrameworkElement details;
    private readonly TabControl detailTabs;
    private readonly TabItem historyTab;
    private readonly TabItem turnsTab;
    private readonly ScrollViewer turnsScroll;
    private readonly ToolTip contextTip;
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    private readonly DispatcherTimer timer;
    private readonly DispatcherTimer focusTimer;
    private readonly AccountQuotaHistory quotaHistory;
    private readonly DesktopFocus desktopFocus = new DesktopFocus();
    private readonly string executable;
    private readonly string pinnedThreadId;
    private string statusKey = "Connecting";
    private string focusedId;
    private ThreadInfo thread;
    private UsageTail tail;
    private UsageSnapshot usage;
    private OutputSpeedSample speed;
    private bool speedActive;
    private bool speedSampleTooShort;
    private AccountQuota quota = new AccountQuota();
    private CodexClient client;
    private bool refreshing;
    private bool checkingFocus;
    private bool readingQuota;
    private bool readingDesktopSettings;
    private bool closing;
    private bool quotaStale;
    private CancellationTokenSource compactionRead;
    private FileInfo compactionFile;
    private string compactionStatus = "CompactionUnavailable";
    private DateTimeOffset[] compactionTimes = new DateTimeOffset[0];
    private string codexTheme;
    private bool lightTheme;
    private DateTimeOffset nextConnection;
    private DateTimeOffset nextThreads;
    private DateTimeOffset nextUsage;
    private DateTimeOffset nextQuota;
    private DateTimeOffset nextDesktopSettings;
    private DateTimeOffset? quotaReadAt;
    private DateTimeOffset? observedFiveHourReset;
    private DateTimeOffset? observedWeeklyReset;

    public event PropertyChangedEventHandler PropertyChanged;
    public event Action<UiStrings, string> DesktopAppearanceRead;

    public Viewer(Window window, string executable, string threadId, OverlayPosition savedPosition, AccountQuotaHistory quotaHistory)
    {
        this.executable = executable;
        this.quotaHistory = quotaHistory;
        pinnedThreadId = threadId;
        Words = UiStrings.FromLocale(null);
        History = new HistoryPanel(Words, lifetime.Token);
        Turns = new TurnPanel(Words, quotaHistory);
        FiveHourQuota = new QuotaDisplay(this, () => quota.FiveHour, "FiveHourLeft", "FiveHourQuotaLeft", "FiveHourShortTitle");
        WeeklyQuota = new QuotaDisplay(this, () => quota.Weekly, "WeekLeft", "WeeklyQuotaLeft", "WeeklyShortTitle");
        Tokens = TokenRows(null);
        summary = (ToggleButton)window.FindName("Summary");
        tokenMetric = (ToggleButton)window.FindName("TokenMetric");
        details = (FrameworkElement)window.FindName("Details");
        detailTabs = (TabControl)window.FindName("DetailTabs");
        historyTab = (TabItem)window.FindName("HistoryTab");
        turnsTab = (TabItem)window.FindName("TurnsTab");
        turnsScroll = (ScrollViewer)window.FindName("TurnsScroll");
        contextTip = (ToolTip)((Border)window.FindName("ContextMetric")).ToolTip;
        contextTip.Opened += delegate { ReadCompactions(); };
        detailTabs.SelectionChanged += delegate(object sender, SelectionChangedEventArgs e) {
            if (e.Source != detailTabs || details.Visibility != Visibility.Visible) return;
            SyncDetailButtons();
            if (detailTabs.SelectedItem == turnsTab)
            {
                turnsScroll.ScrollToTop();
                Turns.Open();
            }
            else
            {
                Turns.Close();
                if (detailTabs.SelectedItem == historyTab) History.Refresh();
                else ReadCompactions();
            }
        };
        ((RadioButton)window.FindName("HistoryToday")).Checked += delegate { History.SetRange(1); };
        ((RadioButton)window.FindName("HistoryWeek")).Checked += delegate { History.SetRange(7); };
        ((RadioButton)window.FindName("HistoryMonth")).Checked += delegate { History.SetRange(UsageHistory.MaxDays); };
        summary.Click += delegate { ToggleDetails((TabItem)detailTabs.Items[0]); };
        tokenMetric.Click += delegate { ToggleDetails(turnsTab); };
        ((Button)window.FindName("LoadEarlierTurns")).Click += delegate { Turns.ShowMore(); };
        var band = (Border)window.FindName("MetricsBand");
        var handle = (Thumb)window.FindName("MoveBar");
        placement = new CodexWindow(window, band, details, handle, savedPosition, CloseDetails);
        ((Button)window.FindName("Refresh")).Click += ForceRefresh;
        window.PreviewKeyDown += delegate(object sender, KeyEventArgs key) {
            if (key.Key != Key.Escape || details.Visibility != Visibility.Visible) return;
            var source = detailTabs.SelectedItem == turnsTab ? tokenMetric : summary;
            CloseDetails();
            source.Focus();
            key.Handled = true;
        };
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += Tick;
        focusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        focusTimer.Tick += CheckFocus;
        window.IsVisibleChanged += delegate {
            if (!window.IsVisible) { timer.Stop(); focusTimer.Stop(); return; }
            nextDesktopSettings = DateTimeOffset.MinValue;
            timer.Start();
            focusTimer.Start();
            CheckFocus(null, EventArgs.Empty);
            Tick(null, EventArgs.Empty);
        };
        window.Closed += delegate {
            closing = true;
            lifetime.Cancel();
            lifetime.Dispose();
            Turns.Dispose();
            if (compactionRead != null) compactionRead.Cancel();
            timer.Stop();
            focusTimer.Stop();
            if (client != null) client.Dispose();
        };
        placement.Start();
    }

    public void Recenter() { placement.ResetPosition(); }

    public UiStrings Words { get; private set; }
    public HistoryPanel History { get; private set; }
    public TurnPanel Turns { get; private set; }
    public string CompactionDetails
    {
        get
        {
            if (compactionStatus != null) return Words[compactionStatus];
            return string.Join(Environment.NewLine, Array.ConvertAll(compactionTimes,
                at => at.ToLocalTime().ToString("g", Words.Culture)));
        }
    }
    public bool HasCompactions { get { return compactionStatus == null && compactionTimes.Length > 0; } }
    public bool ShowCompactionText { get { return !HasCompactions; } }
    public string CompactionCountBadge { get { return HasCompactions ? Words.Format("CompactionCount", compactionTimes.Length) : ""; } }
    public string[] CompactionTimeList
    {
        get
        {
            return Array.ConvertAll(compactionTimes, at => at.ToLocalTime().ToString("MM/dd HH:mm", Words.Culture));
        }
    }
    public XmlLanguage DisplayLanguage { get { return XmlLanguage.GetLanguage(Words.Culture.Name); } }
    public string Status { get { return Words[statusKey]; } }
    public string QuotaStatus
    {
        get
        {
            if (quotaStale) return Words[quota.HasData ? "StaleQuota" : "QuotaReadFailed"];
            if (!quotaReadAt.HasValue) return Words["WaitQuota"];
            return quota.HasData ? Words.Format("QuotaReadAt", quotaReadAt.Value.ToString("HH:mm:ss", Words.Culture)) : Words["NoQuota"];
        }
    }
    public QuotaDisplay FiveHourQuota { get; private set; }
    public QuotaDisplay WeeklyQuota { get; private set; }
    public bool HasResetCredits { get { return quota.AvailableResets.HasValue; } }
    public bool HasAvailableResetCredits { get { return quota.AvailableResets > 0; } }
    public double OverlayWidth { get { return HasResetCredits ? 556 : 496; } }
    public double ShadowOpacity { get { return lightTheme ? 0.11 : 0.34; } }
    public Brush SurfacePanel { get { return lightTheme ? LightPanelSurface : DarkPanelSurface; } }
    public Brush SurfaceHud { get { return lightTheme ? LightHudSurface : DarkHudSurface; } }
    public Brush SurfaceCard { get { return lightTheme ? LightCardSurface : DarkCardSurface; } }
    public Brush SurfaceSubtle { get { return lightTheme ? LightSubtleSurface : DarkSubtleSurface; } }
    public Brush SurfaceSegTrack { get { return lightTheme ? LightSegTrackSurface : DarkSegTrackSurface; } }
    public Brush SurfaceSegActive { get { return lightTheme ? LightSegActiveSurface : DarkSegActiveSurface; } }
    public Brush SurfaceHover { get { return lightTheme ? LightHoverSurface : DarkHoverSurface; } }
    public Brush SurfaceActivePill { get { return lightTheme ? LightActivePillSurface : DarkActivePillSurface; } }
    public Brush BorderOuter { get { return lightTheme ? LightOuterBorder : DarkOuterBorder; } }
    public Brush BorderSubtle { get { return lightTheme ? LightSubtleBorder : DarkSubtleBorder; } }
    public Brush TrackBrush { get { return lightTheme ? LightTrackSurface : DarkTrackSurface; } }
    public Brush MutedInk { get { return lightTheme ? LightMutedInk : DarkMutedInk; } }
    public Brush AccentInk { get { return lightTheme ? LightAccentInk : DarkAccentInk; } }
    public Brush AccentSoftBg { get { return lightTheme ? LightAccentSoft : DarkAccentSoft; } }
    public Brush InfoSoftBg { get { return lightTheme ? LightInfoSoft : DarkInfoSoft; } }
    public Brush WarnInk { get { return lightTheme ? LightWarnInk : DarkWarnInk; } }
    public Brush WarnSoftBg { get { return lightTheme ? LightWarnSoft : DarkWarnSoft; } }
    public Brush DangerInk { get { return lightTheme ? LightDangerInk : DarkDangerInk; } }
    public Brush StatusDotBrush
    {
        get
        {
            if (statusKey == "MissingCli" || statusKey == "SpecifiedCliMissing" || statusKey == "Reconnecting") return DangerInk;
            if (quotaStale || statusKey == "Connecting" || statusKey == "LoadingSession" ||
                statusKey == "SessionRetry" || statusKey == "UsageRetry") return WarnInk;
            return AccentInk;
        }
    }
    public string ResetCreditCount { get { return Format(quota.AvailableResets); } }
    public Brush ResetCreditAccent { get { return HasAvailableResetCredits ? BarSpeedInk : BarGripInk; } }
    public string ResetCreditExpiry
    {
        get
        {
            var expiry = quota.NextResetCreditExpiry;
            return expiry.HasValue
                ? expiry.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'zzz", Words.Culture)
                : Words["ResetCreditExpiryUnknown"];
        }
    }
    public List<TokenRow> Tokens { get; private set; }
    public bool IsLightTheme { get { return lightTheme; } }
    public string Model { get { return (usage == null ? null : usage.Model) ?? (thread == null ? Words["WaitingForSession"] : thread.Model ?? Words["ModelUnknown"]); } }
    public string Effort
    {
        get
        {
            var effort = (usage == null ? null : usage.Effort) ?? (thread == null ? null : thread.Effort);
            return effort == null ? "" : Words.Format("ReasoningEffort", Words.EffortLabel(effort));
        }
    }
    public bool HasEffort { get { return Effort.Length > 0; } }
    public bool HasSpeed { get { return speed != null; } }
    public string ContextUsed { get { return Format(usage == null ? null : usage.Last.Total); } }
    public string ContextCapacity { get { return Format(usage == null ? null : usage.Window); } }
    public string ContextLabel { get { return HasContext ? ContextUsed + " / " + ContextCapacity + " tokens" : Words["WaitingForContext"]; } }
    public string ContextRemainingLabel
    {
        get
        {
            if (!HasContext) return "";
            long left = Math.Max(0, usage.Window.Value - usage.Last.Total.Value);
            return Words.Format("ContextRemaining", CompactTokens(left));
        }
    }
    public string ContextPercent { get { return HasContext ? ContextBar.ToString("0.0", Words.Culture) + "%" : "—"; } }
    public double ContextBar { get { return HasContext ? Math.Min(100, 100.0 * usage.Last.Total.Value / usage.Window.Value) : 0; } }
    public bool HasTokenComposition { get { return usage != null && usage.Total.Total.GetValueOrDefault() > 0; } }
    public GridLength CachedShare { get { return CompositionStar(usage == null ? 0 : usage.Total.Cached.GetValueOrDefault()); } }
    public GridLength UncachedShare { get { return CompositionStar(usage == null ? 0 : usage.Total.NewInput.GetValueOrDefault()); } }
    public GridLength OutputShare { get { return CompositionStar(usage == null ? 0 : usage.Total.Output.GetValueOrDefault()); } }
    public string HitRateSummary { get { return Words.Format("HitRateShort", CacheHitPercent); } }
    private GridLength CompositionStar(long part)
    {
        if (!HasTokenComposition || part <= 0) return new GridLength(0, GridUnitType.Pixel);
        long sum = Math.Max(1, usage.Total.Cached.GetValueOrDefault() + usage.Total.NewInput.GetValueOrDefault() + usage.Total.Output.GetValueOrDefault());
        return new GridLength(Math.Max(0.02, (double)part / sum), GridUnitType.Star);
    }
    public Geometry ContextArc { get { return Ring(ContextBar); } }
    public Brush BarContextAccent { get { return HasContext ? UsageAccent(ContextBar, lightTheme) : BarGripInk; } }
    public Brush BarGripInk { get { return lightTheme ? LightGripInk : DarkGripInk; } }
    public Brush BarTokenInk { get { return lightTheme ? LightTokenInk : DarkTokenInk; } }
    public Brush BarCacheInk
    {
        get
        {
            double hitRate = CacheHitFraction;
            var neutral = lightTheme ? LightGripInk : DarkGripInk;
            return hitRate == 0 ? neutral : BlendInk(neutral.Color, lightTheme ? LightCacheTint : DarkCacheTint, hitRate);
        }
    }
    public Brush BarSpeedInk { get { return lightTheme ? LightSpeedInk : DarkSpeedInk; } }
    public string ShortContextPercent { get { return HasContext ? ContextBar.ToString("0", CultureInfo.InvariantCulture) + "%" : "—"; } }
    public string ShortTokenTotal { get { return CompactTokens(usage == null ? null : usage.Total.Total); } }
    public double CacheHitFraction { get { return usage == null ? 0 : usage.Total.CacheHitRate.GetValueOrDefault(); } }
    public string CacheHitPercent { get { return FormatCacheRate(usage == null ? null : usage.Total); } }
    public string LastCacheHitSummary { get { return FormatCacheRate(usage == null ? null : usage.Last, true); } }
    public string TotalCacheHitSummary { get { return FormatCacheRate(usage == null ? null : usage.Total, true); } }
    public string OutputSpeedText
    {
        get
        {
            if (speed == null)
            {
                if (speedActive) return Words["Measuring"];
                return speedSampleTooShort ? Words["SampleTooShort"] : "— tok/s";
            }
            double rate = speed.Rate;
            if (rate < 0.1) return "<0.1 tok/s";
            var number = rate >= 1000
                ? (rate / 1000).ToString("0.#", CultureInfo.InvariantCulture) + "K"
                : rate.ToString(rate < 10 ? "0.#" : "0", CultureInfo.InvariantCulture);
            return number + " tok/s";
        }
    }
    public string OutputSpeedSource
    {
        get { return speed == null ? "—" : Words[speed.TextOnly ? "TextEstimate" : "ResponseEstimate"]; }
    }
    public string OutputSpeedSampleTime
    {
        get { return speed == null ? "—" : speed.RecordedAt.ToLocalTime().ToString("MM-dd HH:mm:ss", Words.Culture); }
    }
    public string OutputSpeedNote
    {
        get
        {
            if (speedSampleTooShort) return Words.Format("ShortSampleNote", OutputSpeed.MinimumSampleMilliseconds);
            if (speed != null) return "";
            return Words[speedActive ? "WaitingForSample" : "SampleUnavailable"];
        }
    }
    public string UsageTime
    {
        get
        {
            return usage != null && usage.ObservedAt.HasValue
                ? Words.Format("UsageUpdatedAt", usage.ObservedAt.Value.ToLocalTime().ToString("HH:mm:ss", Words.Culture))
                : Words["UsageTimeUnknown"];
        }
    }
    private bool HasContext { get { return usage != null && usage.Window.GetValueOrDefault() > 0 && usage.Last.Total.HasValue; } }
    private string TargetId { get { return pinnedThreadId ?? focusedId; } }

    private async void CheckFocus(object sender, EventArgs e)
    {
        if (closing || checkingFocus || pinnedThreadId != null) return;
        checkingFocus = true;
        try
        {
            string current = await Task.Run((Func<string>)desktopFocus.Read);
            if (closing || focusedId == current) return;
            focusedId = current;
            ResetSelection();
        }
        finally { checkingFocus = false; }
    }

    private void ResetSelection()
    {
        nextThreads = DateTimeOffset.MinValue;
        SwitchThread(null);
        statusKey = TargetId == null ? "NoOpenSession" : "LoadingSession";
        Changed(null);
        Tick(null, EventArgs.Empty);
    }

    private void ForceRefresh(object sender, RoutedEventArgs e)
    {
        if (detailTabs.SelectedItem == historyTab)
        {
            History.Refresh();
            return;
        }
        if (detailTabs.SelectedItem == turnsTab)
        {
            Turns.Refresh();
            nextThreads = DateTimeOffset.MinValue;
            CheckFocus(null, EventArgs.Empty);
            Tick(null, EventArgs.Empty);
            return;
        }
        nextConnection = nextThreads = nextQuota = nextUsage = nextDesktopSettings = DateTimeOffset.MinValue;
        CheckFocus(null, EventArgs.Empty);
        Tick(null, EventArgs.Empty);
    }

    private async void Tick(object sender, EventArgs e)
    {
        Turns.Refresh();
        if (UpdateBarTheme()) Changed(null);
        else
        {
            FiveHourQuota.UpdateCountdown();
            WeeklyQuota.UpdateCountdown();
        }
        if (closing || refreshing) return;
        var now = DateTimeOffset.UtcNow;
        bool needsConnection = client == null || client.Closed;
        if (needsConnection && now < nextConnection) return;
        RefreshAfterReset(quota.FiveHour, now, ref observedFiveHourReset);
        RefreshAfterReset(quota.Weekly, now, ref observedWeeklyReset);
        refreshing = true;
        try
        {
            if (needsConnection)
            {
                if (client != null) client.Dispose();
                client = null;
                statusKey = "Connecting";
                Changed("Status");
                client = new CodexClient(CodexClient.FindExecutable(executable));
                await client.InitializeAsync();
                if (closing) return;
                nextThreads = nextQuota = nextDesktopSettings = DateTimeOffset.MinValue;
            }
            if (!readingDesktopSettings && now >= nextDesktopSettings)
            {
                nextDesktopSettings = now.AddSeconds(2);
                RefreshDesktopSettings(client);
            }
            if (!readingQuota && now >= nextQuota)
            {
                nextQuota = now.AddSeconds(45);
                RefreshQuota(client);
            }
            if (now >= nextThreads)
            {
                nextThreads = now.AddSeconds(12);
                try { await LoadSelection(); }
                catch (Exception error)
                {
                    if (!IsRecoverable(error)) throw;
                    statusKey = "SessionRetry";
                }
            }
            if (closing) return;
            if (tail != null && now >= nextUsage)
            {
                nextUsage = now.AddSeconds(1);
                var selectedTail = tail;
                try
                {
                    var snapshot = await Task.Run((Func<UsageSnapshot>)selectedTail.Read);
                    if (closing || selectedTail != tail) return;
                    speed = snapshot.Speed.Latest;
                    speedActive = snapshot.Speed.IsActive;
                    speedSampleTooShort = snapshot.Speed.LastSampleTooShort;
                    if (usage != snapshot || lastRenderedTokens != snapshot.Last)
                    {
                        usage = snapshot;
                        lastRenderedTokens = snapshot.Last;
                        Tokens = TokenRows(snapshot);
                    }
                    statusKey = pinnedThreadId == null
                        ? (snapshot.ObservedAt.HasValue ? "FollowUsage" : "FollowUsagePending")
                        : (snapshot.ObservedAt.HasValue ? "PinnedUsage" : "PinnedUsagePending");
                }
                catch (Exception error)
                {
                    if (!IsRecoverable(error) && !(error is ArgumentException) && !(error is NotSupportedException)) throw;
                    statusKey = "UsageRetry";
                }
            }
        }
        catch (Exception error)
        {
            if (!IsRecoverable(error) && !(error is System.ComponentModel.Win32Exception)) throw;
            if (client != null) client.Dispose();
            client = null;
            statusKey = error is FileNotFoundException
                ? (string.IsNullOrWhiteSpace(executable) ? "MissingCli" : "SpecifiedCliMissing") : "Reconnecting";
            nextConnection = DateTimeOffset.UtcNow.AddSeconds(8);
            quotaStale = true;
        }
        finally
        {
            refreshing = false;
            if (!closing) Changed(null);
        }
    }

    private bool UpdateBarTheme()
    {
        bool useLightTheme = UsesLightTheme(codexTheme);
        if (lightTheme == useLightTheme) return false;
        lightTheme = useLightTheme;
        return true;
    }

    public static bool UsesLightTheme(string preference)
    {
        return preference == "light" ||
            (preference != "dark" && !Equals(Registry.GetValue(WindowsThemeKey, "AppsUseLightTheme", 1), 0));
    }

    private void ApplyDesktopSettings(Json desktop)
    {
        codexTheme = desktop.Text("appearanceTheme");
        bool themeChanged = UpdateBarTheme();
        var words = UiStrings.FromLocale(desktop.Text("localeOverride"));
        bool languageChanged = Words != words;
        if (languageChanged)
        {
            Words = words;
            History.SetLanguage(words);
            Turns.SetLanguage(words);
            Tokens = TokenRows(usage);
        }
        var handler = DesktopAppearanceRead;
        if (handler != null) handler(Words, codexTheme);
        if (themeChanged || languageChanged) Changed(null);
    }

    private async void RefreshDesktopSettings(CodexClient source)
    {
        readingDesktopSettings = true;
        try
        {
            var result = await source.RequestAsync("config/read", new { includeLayers = false });
            if (closing || source != client) return;
            var config = result.Object("config");
            if (config != null) ApplyDesktopSettings(config.Object("desktop"));
        }
        catch (Exception error)
        {
            if (!IsRecoverable(error)) throw;
            // Keep the last settings during a transient read failure.
        }
        finally { readingDesktopSettings = false; }
    }

    private TokenCount lastRenderedTokens;

    private async void RefreshQuota(CodexClient source)
    {
        readingQuota = true;
        var requestedAt = DateTimeOffset.UtcNow;
        try
        {
            var result = await source.RequestAsync("account/rateLimits/read");
            if (closing || source != client) return;
            quota = AccountQuota.Read(result);
            var readAt = DateTimeOffset.UtcNow;
            quotaReadAt = readAt.ToLocalTime();
            quotaHistory.Record(quota, requestedAt, readAt);
            quotaStale = false;
        }
        catch (Exception error)
        {
            if (!IsRecoverable(error)) throw;
            if (source == client) quotaStale = true;
        }
        finally
        {
            readingQuota = false;
            if (!closing && source == client) Changed(null);
        }
    }

    private void RefreshAfterReset(QuotaWindow window, DateTimeOffset now, ref DateTimeOffset? observedReset)
    {
        if (window == null || !window.ResetsAt.HasValue || window.ResetsAt > now || window.ResetsAt == observedReset) return;
        observedReset = window.ResetsAt;
        nextQuota = now;
    }

    private async Task LoadSelection()
    {
        var selection = TargetId;
        if (selection == null)
        {
            statusKey = "NoOpenSession";
            return;
        }
        var result = await client.RequestAsync("thread/read", new { threadId = selection, includeTurns = false });
        if (closing || selection != TargetId) return;
        var selected = ThreadInfo.Read(result.Object("thread"));
        SwitchThread(selected);
        if (selected == null) statusKey = "WaitLocalSession";
        else if (tail == null) statusKey = "NoLocalUsage";
    }

    private void SwitchThread(ThreadInfo selected)
    {
        bool changed = thread == null || selected == null || thread.Id != selected.Id || thread.Rollout != selected.Rollout;
        thread = selected;
        if (!changed) return;
        tail = selected == null || selected.Rollout == null ? null : new UsageTail(selected.Rollout);
        Turns.SetThread(selected);
        if (detailTabs.SelectedItem == turnsTab) turnsScroll.ScrollToTop();
        if (compactionRead != null) compactionRead.Cancel();
        compactionRead = null;
        compactionFile = null;
        compactionTimes = new DateTimeOffset[0];
        compactionStatus = "CompactionUnavailable";
        if (contextTip.IsOpen)
        {
            Changed("CompactionDetails");
            ReadCompactions();
        }
        usage = null;
        speed = null;
        speedActive = false;
        speedSampleTooShort = false;
        lastRenderedTokens = null;
        Tokens = TokenRows(null);
        nextUsage = DateTimeOffset.MinValue;
    }

    private async void ReadCompactions()
    {
        if (thread == null || thread.Rollout == null || closing || compactionRead != null) return;
        var path = thread.Rollout;
        var previous = compactionFile;
        var request = new CancellationTokenSource();
        compactionRead = request;
        if (previous == null)
        {
            compactionStatus = "CompactionLoading";
            Changed("CompactionDetails");
        }
        try
        {
            var result = await Task.Run(() => {
                var file = new FileInfo(File.Exists(path) ? path : path + ".gz");
                long length = file.Length;
                if (previous != null && file.FullName == previous.FullName &&
                    length == previous.Length && file.LastWriteTimeUtc == previous.LastWriteTimeUtc) return null;
                var log = RolloutUsage.Read(file.FullName, false, request.Token);
                return Tuple.Create(file, log.RecentCompactions);
            });
            if (closing || compactionRead != request || result == null) return;
            compactionFile = result.Item1;
            compactionTimes = result.Item2;
            compactionStatus = compactionTimes.Length == 0 ? "CompactionEmpty" : null;
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            if (!IsRecoverable(error) && !(error is InvalidDataException) && !(error is ArgumentException) &&
                !(error is NotSupportedException)) throw;
            if (compactionRead == request)
            {
                compactionFile = null;
                compactionStatus = "CompactionUnavailable";
            }
        }
        finally
        {
            if (compactionRead == request)
            {
                compactionRead = null;
                if (!closing)
                {
                    Changed("CompactionDetails");
                    Changed("HasCompactions");
                    Changed("ShowCompactionText");
                    Changed("CompactionCountBadge");
                    Changed("CompactionTimeList");
                }
            }
            request.Dispose();
        }
    }

    private static bool IsRecoverable(Exception e)
    {
        return e is IOException || e is TimeoutException || e is UnauthorizedAccessException || e is InvalidOperationException;
    }

    private void ToggleDetails(TabItem tab)
    {
        if (details.Visibility == Visibility.Visible &&
            (detailTabs.SelectedItem == tab || (tab != turnsTab && detailTabs.SelectedItem == historyTab)))
        {
            CloseDetails();
            return;
        }
        details.Visibility = Visibility.Visible;
        detailTabs.SelectedItem = tab;
        if (tab == detailTabs.Items[0]) ReadCompactions();
        SyncDetailButtons();
    }

    private void CloseDetails()
    {
        details.Visibility = Visibility.Collapsed;
        Turns.Close();
        detailTabs.SelectedIndex = 0;
        SyncDetailButtons();
    }

    private void SyncDetailButtons()
    {
        bool open = details.Visibility == Visibility.Visible;
        tokenMetric.IsChecked = open && detailTabs.SelectedItem == turnsTab;
        summary.IsChecked = open && detailTabs.SelectedItem != turnsTab;
    }

    private void Changed(string name)
    {
        if (name == null)
        {
            FiveHourQuota.Changed(null);
            WeeklyQuota.Changed(null);
        }
        var handler = PropertyChanged;
        if (handler != null) handler(this, new PropertyChangedEventArgs(name));
    }

    private string Format(long? value) { return value.HasValue ? value.Value.ToString("N0", Words.Culture) : "—"; }

    private string FormatCacheRate(TokenCount counts, bool includeCounts = false)
    {
        var ratio = counts == null ? null : counts.CacheHitRate;
        if (!ratio.HasValue) return "—";
        var percent = ratio.Value.ToString("0.#%", Words.Culture);
        return includeCounts ? percent + " · " + Format(counts.Cached) + " / " + Format(counts.Input) : percent;
    }

    private static string CompactTokens(long? value)
    {
        if (!value.HasValue) return "—";
        if (value.Value >= 1000000000) return (value.Value / 1000000000.0).ToString("0.#", CultureInfo.InvariantCulture) + "B";
        if (value.Value >= 1000000) return (value.Value / 1000000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        if (value.Value >= 1000) return (value.Value / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";
        return value.Value.ToString(CultureInfo.InvariantCulture);
    }

    private static Geometry Ring(double percent)
    {
        const double center = 8;
        const double radius = 6.5;
        if (percent <= 0) return Geometry.Empty;
        if (percent >= 100) return new EllipseGeometry(new Point(center, center), radius, radius);
        double angle = percent * 2 * Math.PI / 100;
        var end = new Point(center + radius * Math.Sin(angle), center - radius * Math.Cos(angle));
        var figure = new PathFigure { StartPoint = new Point(center, center - radius), IsFilled = false };
        figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, percent > 50, SweepDirection.Clockwise, true));
        return new PathGeometry(new[] { figure });
    }

    internal static SolidColorBrush UsageAccent(double pressure, bool lightBackground)
    {
        Color green = lightBackground ? Color.FromRgb(19, 120, 94) : Color.FromRgb(130, 214, 181);
        Color amber = lightBackground ? Color.FromRgb(168, 93, 21) : Color.FromRgb(232, 186, 109);
        Color red = lightBackground ? Color.FromRgb(178, 58, 75) : Color.FromRgb(232, 130, 143);
        Color start = pressure <= 75 ? green : amber;
        Color end = pressure <= 75 ? amber : red;
        double blend = Math.Max(0, Math.Min(1, pressure <= 75 ? (pressure - 45) / 30 : (pressure - 75) / 25));
        return BlendInk(start, end, blend);
    }

    private static SolidColorBrush BlendInk(Color start, Color end, double fraction)
    {
        return Ink(
            (byte)Math.Round(start.R + (end.R - start.R) * fraction),
            (byte)Math.Round(start.G + (end.G - start.G) * fraction),
            (byte)Math.Round(start.B + (end.B - start.B) * fraction));
    }

    private static SolidColorBrush Ink(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush Ink(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private List<TokenRow> TokenRows(UsageSnapshot usage)
    {
        var last = usage == null ? new TokenCount() : usage.Last;
        var total = usage == null ? new TokenCount() : usage.Total;
        return new List<TokenRow> {
            new TokenRow(Words["Input"], Format(last.Input), Format(total.Input), false, false, false, false),
            new TokenRow("↳ " + Words["CachedInput"], Format(last.Cached), Format(total.Cached), true, false, true, false),
            new TokenRow("↳ " + Words["CacheHitRateShort"], FormatCacheRate(last), FormatCacheRate(total), true, false, true, false),
            new TokenRow("↳ " + Words["UncachedInput"], Format(last.NewInput), Format(total.NewInput), true, false, false, false),
            new TokenRow("↳ " + Words["CacheWrites"], Format(last.CacheWrite), Format(total.CacheWrite), true, false, false, false),
            new TokenRow(Words["Output"], Format(last.Output), Format(total.Output), false, false, false, true),
            new TokenRow("↳ " + Words["Reasoning"], Format(last.Reasoning), Format(total.Reasoning), true, false, false, false),
            new TokenRow(Words["Total"], Format(last.Total), Format(total.Total), false, true, false, true)
        };
    }

    internal sealed class QuotaDisplay : INotifyPropertyChanged
    {
        private readonly Viewer owner;
        private readonly Func<QuotaWindow> readWindow;
        private readonly string captionKey;
        private readonly string titleKey;
        private readonly string shortTitleKey;

        public QuotaDisplay(Viewer owner, Func<QuotaWindow> readWindow, string captionKey, string titleKey, string shortTitleKey)
        {
            this.owner = owner;
            this.readWindow = readWindow;
            this.captionKey = captionKey;
            this.titleKey = titleKey;
            this.shortTitleKey = shortTitleKey;
        }

        public UiStrings Words { get { return owner.Words; } }
        public XmlLanguage DisplayLanguage { get { return owner.DisplayLanguage; } }
        public bool IsLightTheme { get { return owner.IsLightTheme; } }
        public double ShadowOpacity { get { return owner.ShadowOpacity; } }
        public Brush SurfacePanel { get { return owner.SurfacePanel; } }
        public Brush SurfaceCard { get { return owner.SurfaceCard; } }
        public Brush BorderOuter { get { return owner.BorderOuter; } }
        public Brush BorderSubtle { get { return owner.BorderSubtle; } }
        public Brush TrackBrush { get { return owner.TrackBrush; } }
        public Brush BarTokenInk { get { return owner.BarTokenInk; } }
        public Brush BarGripInk { get { return owner.BarGripInk; } }
        public Brush MutedInk { get { return owner.MutedInk; } }
        public string Caption { get { return Words[captionKey]; } }
        public string Title { get { return Words[titleKey]; } }
        public string ShortTitle { get { return Words[shortTitleKey]; } }
        public double Remaining { get { var window = readWindow(); return window == null ? 0 : window.Remaining; } }
        public Geometry Arc { get { return Ring(Remaining); } }
        public Brush Accent { get { return readWindow() == null ? BarGripInk : UsageAccent(100 - Remaining, IsLightTheme); } }
        public string RemainingPercent { get { return FormatPercent(Remaining); } }
        public string UsedPercent { get { return FormatPercent(100 - Remaining); } }
        private string FormatPercent(double value) { return readWindow() == null ? "—" : value.ToString("0.#", Words.Culture) + "%"; }

        public string ResetAt
        {
            get
            {
                var window = readWindow();
                return window == null || !window.ResetsAt.HasValue
                    ? Words["ResetUnknown"] : window.ResetsAt.Value.ToLocalTime().ToString("MM-dd HH:mm:ss 'UTC'zzz", Words.Culture);
            }
        }

        public string ShortResetAt
        {
            get
            {
                var window = readWindow();
                return window == null || !window.ResetsAt.HasValue
                    ? "—" : window.ResetsAt.Value.ToLocalTime().ToString("MM-dd HH:mm", Words.Culture);
            }
        }

        public string Countdown
        {
            get
            {
                var window = readWindow();
                if (window == null || !window.ResetsAt.HasValue) return "—";
                var left = window.ResetsAt.Value - DateTimeOffset.UtcNow;
                if (left <= TimeSpan.Zero) return Words["WaitingForReset"];
                var clock = left.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
                return left.Days == 0 ? clock : Words.Format("CountdownDays", left.Days, clock);
            }
        }
        public string ResetCountdownLabel { get { return Words.Format("ResetInValue", Countdown); } }

        public event PropertyChangedEventHandler PropertyChanged;

        public void Changed(string name)
        {
            var handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }

        public void UpdateCountdown()
        {
            Changed("Countdown");
            Changed("ResetCountdownLabel");
        }
    }
}

internal sealed class TokenRow
{
    public string Label { get; private set; }
    public string Last { get; private set; }
    public string Total { get; private set; }
    public bool IsSubRow { get; private set; }
    public bool IsTotal { get; private set; }
    public bool IsCacheHighlight { get; private set; }
    public bool HasTopRule { get; private set; }

    public TokenRow(string label, string last, string total, bool isSubRow, bool isTotal, bool isCacheHighlight, bool hasTopRule)
    {
        Label = label;
        Last = last;
        Total = total;
        IsSubRow = isSubRow;
        IsTotal = isTotal;
        IsCacheHighlight = isCacheHighlight;
        HasTopRule = hasTopRule;
    }
}
