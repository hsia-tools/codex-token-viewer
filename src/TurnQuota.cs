using System;
using Json = System.Collections.Generic.Dictionary<string, object>;

internal sealed class TurnQuotaReadings
{
    public static readonly TurnQuotaReadings Empty = new TurnQuotaReadings(null, null);
    public readonly QuotaObservation FiveHour;
    public readonly QuotaObservation Weekly;

    private TurnQuotaReadings(QuotaObservation fiveHour, QuotaObservation weekly)
    {
        FiveHour = fiveHour;
        Weekly = weekly;
    }

    public static TurnQuotaReadings Read(Json bucket, DateTimeOffset at)
    {
        var id = bucket.Text("limit_id");
        if (!string.IsNullOrEmpty(id) && !string.Equals(id, "codex", StringComparison.OrdinalIgnoreCase)) return Empty;
        QuotaObservation fiveHour = null;
        QuotaObservation weekly = null;
        foreach (var window in new[] { bucket.Object("primary"), bucket.Object("secondary") })
        {
            var minutes = window.Integer("window_minutes");
            if (minutes != 300 && minutes != 10080) continue;
            var reading = QuotaObservation.Read(window, at);
            if (reading == null) continue;
            if (minutes == 300) fiveHour = reading;
            else weekly = reading;
        }
        return fiveHour == null && weekly == null ? Empty : new TurnQuotaReadings(fiveHour, weekly);
    }

    public TurnQuotaReadings With(TurnQuotaReadings newer)
    {
        if (newer == Empty) return this;
        return new TurnQuotaReadings(Latest(FiveHour, newer.FiveHour), Latest(Weekly, newer.Weekly));
    }

    private static QuotaObservation Latest(QuotaObservation previous, QuotaObservation newer)
    {
        return newer != null && (previous == null || newer.At >= previous.At) ? newer : previous;
    }
}

internal sealed class QuotaObservation
{
    public readonly double Remaining;
    public readonly DateTimeOffset At;
    public readonly DateTimeOffset ResetsAt;
    public readonly DateTimeOffset RequestedAt;
    public readonly bool IsBackup;

    private QuotaObservation(double remaining, DateTimeOffset at, DateTimeOffset resetsAt, DateTimeOffset requestedAt, bool isBackup)
    {
        Remaining = remaining;
        At = at;
        ResetsAt = resetsAt;
        RequestedAt = requestedAt;
        IsBackup = isBackup;
    }

    public static QuotaObservation Read(Json window, DateTimeOffset at)
    {
        var used = window.Number("used_percent");
        var reset = Data.Unix(window.Integer("resets_at"));
        return used >= 0 && used <= 100 && reset > at ? new QuotaObservation(100 - used.Value, at, reset.Value, at, false) : null;
    }

    public static QuotaObservation FromPoll(QuotaWindow window, DateTimeOffset requestedAt, DateTimeOffset readAt)
    {
        return window == null ? null : FromPoll(window.Remaining, requestedAt, readAt, window.ResetsAt);
    }

    public static QuotaObservation FromPoll(double? remaining, DateTimeOffset requestedAt, DateTimeOffset readAt,
        DateTimeOffset? resetsAt)
    {
        if (!(resetsAt > readAt) || requestedAt > readAt || !(remaining >= 0 && remaining <= 100)) return null;
        return new QuotaObservation(remaining.Value, readAt, resetsAt.Value, requestedAt, true);
    }
}

internal sealed class QuotaGap
{
    private readonly DateTimeOffset? started;
    private readonly DateTimeOffset ended;
    private readonly QuotaObservation logBefore;
    private readonly QuotaObservation logAfter;

    private QuotaGap(DateTimeOffset? started, DateTimeOffset ended, QuotaObservation logBefore, QuotaObservation logAfter)
    {
        this.started = started;
        this.ended = ended;
        this.logBefore = logBefore;
        this.logAfter = logAfter;
    }

    public static QuotaGap Find(QuotaObservation before, QuotaObservation after, DateTimeOffset? started,
        DateTimeOffset? firstUsage, DateTimeOffset? lastUsage, DateTimeOffset? ended)
    {
        if (!firstUsage.HasValue || !lastUsage.HasValue || !ended.HasValue || lastUsage.Value > ended.Value) return null;
        if (before != null && before.At > firstUsage.Value) before = null;
        if (after != null && (after.At < lastUsage.Value || after.At > ended.Value)) after = null;
        if ((before != null && after != null) ||
            (before == null && (!started.HasValue || started.Value > firstUsage.Value))) return null;
        return new QuotaGap(started, ended.Value, before, after);
    }

    public ObservedQuotaChange Fill(QuotaWindowHistory history)
    {
        var before = logBefore ?? history.Before(started.Value);
        var after = logAfter ?? history.After(ended);
        return ObservedQuotaChange.Pair(before, after);
    }
}

internal sealed class ObservedQuotaChange
{
    public readonly QuotaObservation Before;
    public readonly QuotaObservation After;

    private ObservedQuotaChange(QuotaObservation before, QuotaObservation after) { Before = before; After = after; }

    public static ObservedQuotaChange Compare(QuotaObservation before, QuotaObservation after,
        DateTimeOffset? firstUsage, DateTimeOffset? lastUsage, DateTimeOffset? ended)
    {
        if (before == null || after == null || !firstUsage.HasValue || !lastUsage.HasValue || !ended.HasValue ||
            before.At > firstUsage.Value || after.At < lastUsage.Value || after.At > ended.Value) return null;
        return Pair(before, after);
    }

    public static ObservedQuotaChange Pair(QuotaObservation before, QuotaObservation after)
    {
        if (before == null || after == null || before == after || before.At > after.At || before.ResetsAt != after.ResetsAt) return null;
        return new ObservedQuotaChange(before, after);
    }
}
