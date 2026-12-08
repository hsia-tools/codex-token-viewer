using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

internal sealed class TurnPanel : INotifyPropertyChanged
{
    private const int PageSize = 15;
    private readonly AccountQuotaHistory quotaHistory;
    private UiStrings words;
    private TurnLog log;
    private CancellationTokenSource reading;
    private TurnSnapshot[] snapshot;
    private string errorKey;
    private bool visible;
    private bool expandNewest;
    private int limit = PageSize;

    public TurnPanel(UiStrings words, AccountQuotaHistory quotaHistory)
    {
        this.words = words;
        this.quotaHistory = quotaHistory;
        Rows = new ObservableCollection<TurnRow>();
    }

    public event PropertyChangedEventHandler PropertyChanged;
    public ObservableCollection<TurnRow> Rows { get; private set; }
    public bool HasMore { get { return snapshot != null && snapshot.Length > limit; } }
    public string Status
    {
        get
        {
            if (errorKey != null) return words[errorKey];
            if (log == null) return words["TurnNoLocal"];
            if (snapshot == null) return words["CompactionLoading"];
            return snapshot.Length == 0 ? words["TurnEmpty"] : "";
        }
    }

    public void SetThread(ThreadInfo thread)
    {
        if (reading != null) reading.Cancel();
        reading = null;
        log = thread == null || thread.Rollout == null ? null : new TurnLog(thread);
        snapshot = null;
        errorKey = null;
        expandNewest = true;
        limit = PageSize;
        Rows.Clear();
        Changed();
        Refresh();
    }

    public void SetLanguage(UiStrings language)
    {
        words = language;
        Render();
    }

    public void Open()
    {
        visible = true;
        expandNewest = true;
        Refresh();
    }

    public void Close() { visible = false; }

    public void Dispose()
    {
        Close();
        if (reading != null) reading.Cancel();
        reading = null;
    }

    public void ShowMore()
    {
        if (!HasMore) return;
        limit += PageSize;
        Render();
    }

    public async void Refresh()
    {
        if (!visible || log == null || reading != null) return;
        var current = log;
        var request = new CancellationTokenSource();
        reading = request;
        try
        {
            var result = await Task.Run(() => current.Read(request.Token));
            if (reading != request) return;
            errorKey = null;
            snapshot = result;
            Render();
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            if (!(error is IOException) && !(error is InvalidDataException) && !(error is UnauthorizedAccessException) &&
                !(error is ArgumentException) && !(error is NotSupportedException)) throw;
            if (reading == request)
            {
                errorKey = "TurnUnavailable";
                Changed();
            }
        }
        finally
        {
            if (reading == request) reading = null;
            request.Dispose();
        }
    }

    private void Render()
    {
        if (snapshot != null)
        {
            var existing = Rows.ToDictionary(row => row.Id, StringComparer.Ordinal);
            int count = Math.Min(limit, snapshot.Length);
            for (int i = 0; i < count; i++)
            {
                var data = snapshot[i];
                TurnRow row;
                if (!existing.TryGetValue(data.Id, out row))
                {
                    row = new TurnRow();
                    row.Update(data, words, i == 0, quotaHistory);
                    Rows.Insert(i, row);
                }
                else
                {
                    row.Update(data, words, i == 0, quotaHistory);
                    if (Rows[i] != row) Rows.Move(Rows.IndexOf(row), i);
                }
                if (expandNewest)
                {
                    row.IsExpanded = i == 0;
                    row.RequestsExpanded = false;
                }
            }
            while (Rows.Count > count) Rows.RemoveAt(Rows.Count - 1);
            if (count > 0) expandNewest = false;
        }
        Changed();
    }

    private void Changed()
    {
        var handler = PropertyChanged;
        if (handler != null) handler(this, new PropertyChangedEventArgs(null));
    }
}

internal sealed class TurnRow : INotifyPropertyChanged
{
    private TurnSnapshot data;
    private UiStrings words;
    private bool latest;
    private bool expanded;
    private bool requestsExpanded;
    private int quotaReadings;

    public event PropertyChangedEventHandler PropertyChanged;
    public string Id { get { return data.Id; } }
    public string Title { get { return words.Format("TurnTitle", data.Number, data.At.ToLocalTime().ToString("g", words.Culture)); } }
    public string ShortTitle { get { return words.Format("TurnShortTitle", data.Number); } }
    public string TimeText { get { return data.At.ToLocalTime().ToString("HH:mm", words.Culture); } }
    public bool IsRunning { get { return !data.Interrupted && latest && data.Running; } }
    public bool IsInterrupted { get { return data.Interrupted; } }
    public string StatusBadge { get { return IsInterrupted ? words["TurnInterrupted"] : IsRunning ? words["TurnRunning"] : ""; } }
    public bool HasStatusBadge { get { return StatusBadge.Length > 0; } }
    public string Model { get; private set; }
    public string Summary { get; private set; }
    public string Effort { get { return data.Effort == null ? "" : words.Format("ReasoningEffort", words.EffortLabel(data.Effort)); } }
    public bool HasEffort { get { return data.Effort != null; } }
    public bool HasUsage { get { return data.Tokens != null; } }
    public string Total { get { return HasUsage ? Format(data.Tokens.Total ?? data.Tokens.Input + data.Tokens.Output) : "—"; } }
    public string Input { get { return Format(data.Tokens == null ? null : data.Tokens.Input); } }
    public string Output { get { return Format(data.Tokens == null ? null : data.Tokens.Output); } }
    public string Cached { get { return Format(data.Tokens == null ? null : data.Tokens.Cached); } }
    public string Reasoning { get { return Format(data.Tokens == null ? null : data.Tokens.Reasoning); } }
    public string CacheHit { get { return FormatRate(data.Tokens); } }
    public string OutputRate { get { return Speed(data.OutputRate); } }
    public bool HasRequests { get { return data.Requests.Length > 0; } }
    public string NoRequests { get { return words[HasUsage ? "TurnLegacy" : "TurnUsagePending"]; } }
    public string RequestTitle { get { return words.Format("TurnRequestList", data.Requests.Length); } }
    public TurnRequestRow[] Requests { get; private set; }
    public TurnQuotaRow[] QuotaChanges { get; private set; }
    public bool HasQuotaChanges { get { return QuotaChanges.Length > 0; } }
    public bool IsExpanded
    {
        get { return expanded; }
        set { if (expanded != value) { expanded = value; Changed("IsExpanded"); } }
    }
    public bool RequestsExpanded
    {
        get { return requestsExpanded; }
        set { if (requestsExpanded != value) { requestsExpanded = value; Changed("RequestsExpanded"); } }
    }

    public void Update(TurnSnapshot turn, UiStrings language, bool isLatest, AccountQuotaHistory history)
    {
        if (data == turn && words == language && latest == isLatest)
        {
            if ((data.FiveHourGap != null || data.WeeklyGap != null) && quotaReadings != history.Count)
            {
                UpdateQuota(history);
                Changed("QuotaChanges");
                Changed("HasQuotaChanges");
            }
            return;
        }
        data = turn;
        words = language;
        latest = isLatest;
        var models = turn.Requests.Select(request => request.Model).Where(model => model != null).Distinct().ToArray();
        Model = models.Length > 0 ? string.Join(" / ", models) : turn.Model ?? words["ModelUnknown"];
        var duration = turn.Duration.HasValue ? words.Format("TurnDuration", turn.Duration.Value.TotalSeconds) : "";
        var requests = HasRequests ? words.Format("TurnRequestCount", turn.Requests.Length) : "";
        Summary = string.Join(" · ", new[] { requests, duration }.Where(part => part.Length > 0));
        Requests = turn.Requests.Select((request, i) => new TurnRequestRow(
            words.Format("TurnRequestTitle", i + 1, request.At.ToLocalTime().ToString("HH:mm:ss", words.Culture)),
            request.Model ?? turn.Model ?? words["ModelUnknown"],
            words.Format("TurnRequestTokens", Format(request.Tokens.Input), Format(request.Tokens.Output),
                Format(request.Tokens.Cached), FormatRate(request.Tokens)),
            words.Format("TurnRequestIo", Format(request.Tokens.Input), Format(request.Tokens.Output)),
            words.Format("TurnRequestCache", FormatRate(request.Tokens)),
            Speed(request.Timing == null ? (double?)null : request.Timing.Rate))).ToArray();
        UpdateQuota(history);
        Changed(null);
    }

    private void UpdateQuota(AccountQuotaHistory history)
    {
        quotaReadings = history.Count;
        var fiveHour = data.FiveHourChange;
        if (fiveHour == null && data.FiveHourGap != null) fiveHour = data.FiveHourGap.Fill(history.FiveHour);
        var weekly = data.WeeklyChange;
        if (weekly == null && data.WeeklyGap != null) weekly = data.WeeklyGap.Fill(history.Weekly);
        QuotaChanges = new[] { QuotaRow("FiveHourQuotaLeft", fiveHour), QuotaRow("WeeklyQuotaLeft", weekly) }
            .Where(change => change != null).ToArray();
    }

    private TurnQuotaRow QuotaRow(string label, ObservedQuotaChange change)
    {
        if (change == null) return null;
        double before = Math.Round(change.Before.Remaining, 2);
        double after = Math.Round(change.After.Remaining, 2);
        double diff = Math.Round(after - before, 2);
        string range = before.ToString("0.##", words.Culture) + "% → " + after.ToString("0.##", words.Culture) + "%";
        string delta = diff.ToString("+0.##;−0.##;0", words.Culture);
        return new TurnQuotaRow(words[label], range, words.Format("TurnQuotaPoints", delta), diff < 0, diff > 0,
            QuotaReading("TurnQuotaBefore", change.Before), QuotaReading("TurnQuotaAfter", change.After));
    }

    private string QuotaReading(string label, QuotaObservation reading)
    {
        return words.Format(label, reading.At.ToLocalTime().ToString("G", words.Culture),
            words[reading.IsBackup ? "TurnQuotaBackup" : "TurnQuotaSessionLog"]);
    }

    private string Format(long? amount) { return amount.HasValue ? amount.Value.ToString("N0", words.Culture) : "—"; }
    private string FormatRate(TokenCount counts)
    {
        double? rate = counts == null ? null : counts.CacheHitRate;
        return rate.HasValue ? rate.Value.ToString("0.#%", words.Culture) : "—";
    }
    private string Speed(double? rate) { return rate.HasValue ? rate.Value.ToString("0.#", words.Culture) + " tok/s" : "—"; }

    private void Changed(string property)
    {
        var handler = PropertyChanged;
        if (handler != null) handler(this, new PropertyChangedEventArgs(property));
    }
}

internal sealed class TurnQuotaRow
{
    public string Label { get; private set; }
    public string Range { get; private set; }
    public string Delta { get; private set; }
    public bool IsNegative { get; private set; }
    public bool IsPositive { get; private set; }
    public string BeforeReading { get; private set; }
    public string AfterReading { get; private set; }
    public string ReadingDetails { get { return BeforeReading + Environment.NewLine + AfterReading; } }

    public TurnQuotaRow(string label, string range, string delta, bool isNegative, bool isPositive, string beforeReading, string afterReading)
    {
        Label = label;
        Range = range;
        Delta = delta;
        IsNegative = isNegative;
        IsPositive = isPositive;
        BeforeReading = beforeReading;
        AfterReading = afterReading;
    }
}

internal sealed class TurnRequestRow
{
    public string Title { get; private set; }
    public string Model { get; private set; }
    public string Counts { get; private set; }
    public string IoSummary { get; private set; }
    public string CacheSummary { get; private set; }
    public string Speed { get; private set; }
    public bool HasSpeed { get { return Speed != "—"; } }

    public TurnRequestRow(string title, string model, string counts, string ioSummary, string cacheSummary, string speed)
    {
        Title = title;
        Model = model;
        Counts = counts;
        IoSummary = ioSummary;
        CacheSummary = cacheSummary;
        Speed = speed;
    }
}
