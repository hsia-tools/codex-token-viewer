using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

internal sealed class HistoryPanel : INotifyPropertyChanged
{
    private readonly UsageHistory history;
    private readonly CancellationToken cancellation;
    private HistorySnapshot snapshot;
    private bool reading;
    private int days = 7;

    public HistoryPanel(UiStrings words, CancellationToken cancellation)
    {
        Words = words;
        this.cancellation = cancellation;
        history = new UsageHistory(UsageHistory.CodexHome());
        Render();
    }

    public event PropertyChangedEventHandler PropertyChanged;
    public UiStrings Words { get; private set; }
    public HistoryDay[] Days { get; private set; }
    public HistoryModel[] Models { get; private set; }
    public string Tokens { get; private set; }
    public string CacheHit { get; private set; }
    public string AxisStart { get; private set; }
    public string AxisMid { get; private set; }
    public string AxisEnd { get; private set; }
    public DateTime? LatestDay { get { return snapshot == null ? (DateTime?)null : snapshot.Today; } }
    public bool HasData { get { return Models.Length > 0; } }
    public bool ShowTrend { get { return HasData && days > 1; } }
    public string Status
    {
        get
        {
            if (reading) return Words["HistoryLoading"];
            if (snapshot != null && snapshot.Partial) return Words[HasData ? "HistoryPartial" : "HistoryUnavailable"];
            return snapshot != null && !HasData ? Words["HistoryEmpty"] : "";
        }
    }

    public void SetLanguage(UiStrings words)
    {
        Words = words;
        Render();
    }

    public void SetRange(int count)
    {
        if (days == count) return;
        days = count;
        Render();
    }

    public async void Refresh()
    {
        if (reading || cancellation.IsCancellationRequested) return;
        reading = true;
        Changed("Status");
        var today = DateTime.Today;
        try
        {
            snapshot = await Task.Run(() => history.Read(today, cancellation), cancellation);
        }
        catch (OperationCanceledException) { }
        finally
        {
            reading = false;
            if (!cancellation.IsCancellationRequested) Render();
        }
    }

    private void Render()
    {
        var overall = new Totals();
        var byDay = new long[days];
        var byModel = new Dictionary<string, Totals>(StringComparer.Ordinal);
        var start = (snapshot == null ? DateTime.Today : snapshot.Today).AddDays(1 - days);
        if (snapshot != null)
        {
            foreach (var entry in snapshot.Entries)
            {
                int dayIndex = (entry.Day - start).Days;
                if (dayIndex < 0 || dayIndex >= days) continue;
                byDay[dayIndex] += entry.Amount.Total;
                overall.Add(entry.Amount);
                Totals model;
                if (!byModel.TryGetValue(entry.Model, out model)) byModel.Add(entry.Model, model = new Totals());
                model.Add(entry.Amount);
            }
        }
        var peak = byDay.Max();
        Days = byDay.Select((amount, index) => {
            var at = start.AddDays(index);
            var height = amount == 0 ? 0 : Math.Max(4, 62.0 * amount / peak);
            return new HistoryDay(at, height, Words.Format("HistoryDayValue", at.ToString("M", Words.Culture), Format(amount)));
        }).ToArray();
        AxisStart = start.ToString("MM/dd", Words.Culture);
        AxisMid = start.AddDays(days / 2).ToString("MM/dd", Words.Culture);
        AxisEnd = start.AddDays(days - 1).ToString("MM/dd", Words.Culture);
        long totalTokens = Math.Max(1, overall.Tokens);
        Models = byModel.OrderByDescending(pair => pair.Value.Tokens).ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new HistoryModel(pair.Key.Length == 0 ? Words["ModelUnknown"] : pair.Key,
                Format(pair.Value.Tokens), FormatRate(pair.Value), 100.0 * pair.Value.Tokens / totalTokens)).ToArray();
        Tokens = HasData ? Format(overall.Tokens) : "—";
        CacheHit = FormatRate(overall);
        Changed(null);
    }

    private string Format(long count) { return count.ToString("N0", Words.Culture); }

    private string FormatRate(Totals amount)
    {
        return amount.KnownInput > 0 ? ((double)amount.Cached / amount.KnownInput).ToString("0.#%", Words.Culture) : "—";
    }

    private void Changed(string name)
    {
        var handler = PropertyChanged;
        if (handler != null) handler(this, new PropertyChangedEventArgs(name));
    }

    private sealed class Totals
    {
        public long Tokens;
        public long KnownInput;
        public long Cached;

        public void Add(UsageAmount amount)
        {
            Tokens += amount.Total;
            if (!amount.Cached.HasValue) return;
            Cached += amount.Cached.Value;
            KnownInput += amount.Input.Value;
        }
    }
}

internal sealed class HistoryDay
{
    public DateTime Day { get; private set; }
    public double Height { get; private set; }
    public string Label { get; private set; }

    public HistoryDay(DateTime day, double height, string label) { Day = day; Height = height; Label = label; }
}

internal sealed class HistoryModel
{
    public string Name { get; private set; }
    public string Tokens { get; private set; }
    public string CacheHit { get; private set; }
    public double Share { get; private set; }

    public HistoryModel(string name, string tokens, string cacheHit, double share)
    {
        Name = name;
        Tokens = tokens;
        CacheHit = cacheHit;
        Share = share;
    }
}
