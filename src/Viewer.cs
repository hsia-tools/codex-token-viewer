using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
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
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            using (var markup = Assembly.GetExecutingAssembly().GetManifestResourceStream("Viewer.xaml"))
            {
                var window = (Window)XamlReader.Load(markup);
                var viewer = new Viewer(window, Option(args, "--codex"), Option(args, "--thread"));
                window.DataContext = viewer;
                app.MainWindow = window;
                app.Run();
            }
        }
    }

    private static string Option(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}

internal sealed class Viewer : INotifyPropertyChanged
{
    private const string WindowsThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private static readonly SolidColorBrush LightGripInk = Ink(76, 94, 112);
    private static readonly SolidColorBrush DarkGripInk = Ink(193, 206, 221);
    private static readonly SolidColorBrush LightTokenInk = Ink(38, 51, 68);
    private static readonly SolidColorBrush DarkTokenInk = Ink(232, 239, 247);
    private static readonly Color LightCacheTint = Color.FromRgb(9, 105, 93);
    private static readonly Color DarkCacheTint = Color.FromRgb(112, 228, 211);
    private static readonly SolidColorBrush LightSpeedInk = Ink(21, 87, 114);
    private static readonly SolidColorBrush DarkSpeedInk = Ink(179, 223, 246);
    private readonly ComboBox selector;
    private readonly ToggleButton summary;
    private readonly FrameworkElement details;
    private readonly DispatcherTimer timer;
    private readonly DispatcherTimer focusTimer;
    private readonly DesktopFocus desktopFocus = new DesktopFocus();
    private readonly string executable;
    private List<ThreadInfo> recentThreads = new List<ThreadInfo>();
    private string statusKey = "Connecting";
    private string wantedId;
    private string focusedId;
    private ThreadInfo thread;
    private UsageTail tail;
    private UsageSnapshot usage;
    private OutputSpeedSample speed;
    private bool speedActive;
    private bool speedSampleTooShort;
    private WeeklyQuota quota;
    private CodexClient client;
    private bool syncingChoices;
    private bool refreshing;
    private bool checkingFocus;
    private bool listing;
    private bool readingQuota;
    private bool readingDesktopSettings;
    private bool closing;
    private bool quotaStale;
    private string codexTheme;
    private bool lightTheme;
    private DateTimeOffset nextConnection;
    private DateTimeOffset nextThreads;
    private DateTimeOffset nextList;
    private DateTimeOffset nextUsage;
    private DateTimeOffset nextQuota;
    private DateTimeOffset nextDesktopSettings;
    private DateTimeOffset? quotaReadAt;
    private DateTimeOffset? observedReset;

    public event PropertyChangedEventHandler PropertyChanged;

    public Viewer(Window window, string executable, string threadId, OverlayPosition savedPosition = null)
    {
        this.executable = executable;
        wantedId = threadId;
        Words = UiStrings.FromLocale(null);
        Tokens = TokenRows(null);
        selector = (ComboBox)window.FindName("Threads");
        selector.SelectionChanged += SelectThread;
        selector.DropDownClosed += delegate { RenderChoices(); };
        RenderChoices();
        summary = (ToggleButton)window.FindName("Summary");
        details = (FrameworkElement)window.FindName("Details");
        summary.Checked += delegate { details.Visibility = Visibility.Visible; };
        summary.Unchecked += delegate { details.Visibility = Visibility.Collapsed; };
        var band = (Border)window.FindName("MetricsBand");
        var handle = (Thumb)window.FindName("MoveBar");
        var placement = new CodexWindow(window, band, details, handle, savedPosition ?? new OverlayPosition(),
            delegate { summary.IsChecked = false; });
        ((MenuItem)band.ContextMenu.Items[0]).Click += delegate { placement.ResetPosition(); };
        ((MenuItem)band.ContextMenu.Items[1]).Click += delegate { window.Close(); };
        ((Button)window.FindName("Refresh")).Click += ForceRefresh;
        window.PreviewKeyDown += delegate(object sender, KeyEventArgs key) {
            if (key.Key != Key.Escape || selector.IsDropDownOpen || summary.IsChecked != true) return;
            summary.IsChecked = false;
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
        window.Closed += delegate { closing = true; timer.Stop(); focusTimer.Stop(); if (client != null) client.Dispose(); };
        placement.Start();
    }

    public UiStrings Words { get; private set; }
    public XmlLanguage DisplayLanguage { get { return XmlLanguage.GetLanguage(Words.Culture.Name); } }
    public string Status { get { return Words[statusKey]; } }
    public string QuotaStatus
    {
        get
        {
            if (quotaStale) return Words[quota == null ? "QuotaReadFailed" : "StaleQuota"];
            if (!quotaReadAt.HasValue) return Words["WaitQuota"];
            return quota == null ? Words["NoWeeklyQuota"] : Words.Format("QuotaReadAt", quotaReadAt.Value.ToString("HH:mm:ss", Words.Culture));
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
    public string ContextUsed { get { return Format(usage == null ? null : usage.Last.Total); } }
    public string ContextCapacity { get { return Format(usage == null ? null : usage.Window); } }
    public string ContextLabel { get { return HasContext ? ContextUsed + " / " + ContextCapacity + " tokens" : Words["WaitingForContext"]; } }
    public string ContextPercent { get { return HasContext ? ContextBar.ToString("0.0", Words.Culture) + "%" : "—"; } }
    public double ContextBar { get { return HasContext ? Math.Min(100, 100.0 * usage.Last.Total.Value / usage.Window.Value) : 0; } }
    public string QuotaPercent { get { return quota == null ? "—" : quota.Remaining.ToString("0.#", Words.Culture) + "%"; } }
    public double QuotaBar { get { return quota == null ? 0 : quota.Remaining; } }
    public Geometry QuotaArc { get { return Ring(QuotaBar); } }
    public Geometry ContextArc { get { return Ring(ContextBar); } }
    public Brush BarQuotaAccent { get { return quota == null ? BarGripInk : UsageAccent(100 - QuotaBar, lightTheme); } }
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
    public string ResetAt
    {
        get
        {
            return quota == null || !quota.ResetsAt.HasValue
                ? Words["ResetUnknown"] : quota.ResetsAt.Value.ToLocalTime().ToString("MM-dd HH:mm:ss 'UTC'zzz", Words.Culture);
        }
    }
    public string Countdown
    {
        get
        {
            if (quota == null || !quota.ResetsAt.HasValue) return "—";
            var left = quota.ResetsAt.Value - DateTimeOffset.UtcNow;
            if (left <= TimeSpan.Zero) return Words["WaitingForReset"];
            var clock = left.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
            return left.Days == 0 ? clock : Words.Format("CountdownDays", left.Days, clock);
        }
    }
    public string ResetCountdownLabel { get { return Words.Format("ResetInValue", Countdown); } }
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
    private string TargetId { get { return wantedId ?? focusedId; } }

    private async void CheckFocus(object sender, EventArgs e)
    {
        if (closing || checkingFocus) return;
        checkingFocus = true;
        try
        {
            string current = await Task.Run((Func<string>)desktopFocus.Read);
            if (closing || focusedId == current) return;
            focusedId = current;
            if (wantedId == null) ResetSelection();
            else RenderChoices();
        }
        finally { checkingFocus = false; }
    }

    private void SelectThread(object sender, SelectionChangedEventArgs e)
    {
        if (syncingChoices) return;
        var choice = selector.SelectedItem as ThreadChoice;
        wantedId = choice == null ? null : choice.Id;
        ResetSelection();
    }

    private void ResetSelection()
    {
        nextThreads = DateTimeOffset.MinValue;
        SwitchThread(null);
        statusKey = TargetId == null ? "NoOpenSession" : "LoadingSession";
        RenderChoices();
        Changed(null);
        Tick(null, EventArgs.Empty);
    }

    private void ForceRefresh(object sender, RoutedEventArgs e)
    {
        nextConnection = nextThreads = nextList = nextQuota = nextUsage = nextDesktopSettings = DateTimeOffset.MinValue;
        CheckFocus(null, EventArgs.Empty);
        Tick(null, EventArgs.Empty);
    }

    private async void Tick(object sender, EventArgs e)
    {
        if (UpdateBarTheme()) Changed(null);
        else
        {
            Changed("Countdown");
            Changed("ResetCountdownLabel");
        }
        if (closing || refreshing) return;
        var now = DateTimeOffset.UtcNow;
        bool needsConnection = client == null || client.Closed;
        if (needsConnection && now < nextConnection) return;
        if (quota != null && quota.ResetsAt.HasValue && quota.ResetsAt <= now && quota.ResetsAt != observedReset)
        {
            observedReset = quota.ResetsAt;
            nextQuota = now;
        }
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
                nextThreads = nextList = nextQuota = nextDesktopSettings = DateTimeOffset.MinValue;
            }
            if (!readingDesktopSettings && now >= nextDesktopSettings)
            {
                nextDesktopSettings = now.AddSeconds(2);
                RefreshDesktopSettings(client);
            }
            if (!listing && now >= nextList)
            {
                nextList = now.AddSeconds(12);
                RefreshChoices(client);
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
                    statusKey = wantedId == null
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
        bool useLightTheme = codexTheme == "light" ||
            (codexTheme != "dark" && !Equals(Registry.GetValue(WindowsThemeKey, "AppsUseLightTheme", 1), 0));
        if (lightTheme == useLightTheme) return false;
        lightTheme = useLightTheme;
        return true;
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
            Tokens = TokenRows(usage);
            RenderChoices();
        }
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
        try
        {
            var result = await source.RequestAsync("account/rateLimits/read");
            if (closing || source != client) return;
            quota = WeeklyQuota.Read(result);
            quotaReadAt = DateTimeOffset.Now;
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

    private async void RefreshChoices(CodexClient source)
    {
        listing = true;
        try
        {
            var response = await source.RequestAsync("thread/list", new { limit = 24, sortKey = "updated_at" });
            if (closing || source != client) return;
            var rows = response.Get("data") as object[] ?? new object[0];
            recentThreads = rows.OfType<Json>().Select(ThreadInfo.Read).Where(t => t != null).ToList();
            RenderChoices();
        }
        catch (Exception error) { if (!IsRecoverable(error)) throw; }
        finally { listing = false; }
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
        RenderChoices();
        if (selected == null) statusKey = "WaitLocalSession";
        else if (tail == null) statusKey = "NoLocalUsage";
    }

    private string ThreadLabel(ThreadInfo info)
    {
        return string.IsNullOrWhiteSpace(info.Name)
            ? Words.Format("UnnamedSession", info.Id.Substring(0, Math.Min(info.Id.Length, 8))) : info.Name;
    }

    private void RenderChoices()
    {
        if (selector.IsDropDownOpen) return;
        var current = thread != null && thread.Id == focusedId ? thread : recentThreads.Find(t => t.Id == focusedId);
        var choices = new List<ThreadChoice> { new ThreadChoice(null,
            current == null ? Words["FollowSession"] : Words.Format("FollowingNamedSession", ThreadLabel(current))) };
        if (thread != null && !recentThreads.Any(t => t.Id == thread.Id))
            choices.Add(new ThreadChoice(thread.Id, ThreadLabel(thread)));
        choices.AddRange(recentThreads.Select(t => new ThreadChoice(t.Id, ThreadLabel(t))));
        if (wantedId != null && !choices.Any(c => c.Id == wantedId))
            choices.Add(new ThreadChoice(wantedId, Words.Format("SpecifiedSession", wantedId)));
        if (choices.Select(c => c.Id + "\n" + c.Label).SequenceEqual(
            selector.Items.Cast<ThreadChoice>().Select(c => c.Id + "\n" + c.Label))) return;

        syncingChoices = true;
        selector.ItemsSource = choices;
        selector.SelectedItem = choices.First(c => c.Id == wantedId);
        syncingChoices = false;
    }

    private void SwitchThread(ThreadInfo selected)
    {
        bool changed = thread == null || selected == null || thread.Id != selected.Id || thread.Rollout != selected.Rollout;
        thread = selected;
        if (!changed) return;
        tail = selected == null || selected.Rollout == null ? null : new UsageTail(selected.Rollout);
        usage = null;
        speed = null;
        speedActive = false;
        speedSampleTooShort = false;
        lastRenderedTokens = null;
        Tokens = TokenRows(null);
        nextUsage = DateTimeOffset.MinValue;
    }

    private static bool IsRecoverable(Exception e)
    {
        return e is IOException || e is TimeoutException || e is UnauthorizedAccessException || e is InvalidOperationException;
    }

    private void Changed(string name)
    {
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
        Color green = lightBackground ? Color.FromRgb(19, 112, 77) : Color.FromRgb(111, 223, 169);
        Color amber = lightBackground ? Color.FromRgb(144, 76, 17) : Color.FromRgb(255, 201, 99);
        Color red = lightBackground ? Color.FromRgb(176, 50, 75) : Color.FromRgb(255, 109, 129);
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

    private List<TokenRow> TokenRows(UsageSnapshot usage)
    {
        var last = usage == null ? new TokenCount() : usage.Last;
        var total = usage == null ? new TokenCount() : usage.Total;
        return new List<TokenRow> {
            new TokenRow(Words["Input"], Format(last.Input), Format(total.Input)),
            new TokenRow(Words["CachedInput"], Format(last.Cached), Format(total.Cached)),
            new TokenRow(Words["CacheHitRate"], FormatCacheRate(last), FormatCacheRate(total)),
            new TokenRow(Words["UncachedInput"], Format(last.NewInput), Format(total.NewInput)),
            new TokenRow(Words["CacheWrites"], Format(last.CacheWrite), Format(total.CacheWrite)),
            new TokenRow(Words["Output"], Format(last.Output), Format(total.Output)),
            new TokenRow(Words["Reasoning"], Format(last.Reasoning), Format(total.Reasoning)),
            new TokenRow(Words["Total"], Format(last.Total), Format(total.Total))
        };
    }
}

internal sealed class ThreadChoice
{
    public string Id { get; private set; }
    public string Label { get; private set; }
    public ThreadChoice(string id, string label) { Id = id; Label = label; }
}

internal sealed class TokenRow
{
    public string Label { get; private set; }
    public string Last { get; private set; }
    public string Total { get; private set; }
    public TokenRow(string label, string last, string total) { Label = label; Last = last; Total = total; }
}
