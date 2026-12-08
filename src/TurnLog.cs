using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Json = System.Collections.Generic.Dictionary<string, object>;

internal sealed class TurnLog
{
    private readonly string path;
    private readonly string threadId;
    private readonly Dictionary<string, Turn> turns = new Dictionary<string, Turn>(StringComparer.Ordinal);
    private readonly List<Turn> order = new List<Turn>();
    private FileTail tail;
    private bool compressed;
    private long? archiveLength;
    private DateTime archiveWriteTime;
    private bool hasMetadata;
    private long? inheritedEnd;
    private DateTimeOffset? forkedAt;
    private Turn active;
    private TokenCount previousTotal;
    private TurnQuotaReadings latestQuota = TurnQuotaReadings.Empty;

    public TurnLog(ThreadInfo thread)
    {
        path = thread.Rollout;
        threadId = thread.Id;
        tail = new FileTail(path, fromStart: true);
    }

    public TurnSnapshot[] Read(CancellationToken cancellation)
    {
        Action<string> read = line => {
            cancellation.ThrowIfCancellationRequested();
            Apply(line);
        };
        var archive = new FileInfo(path + ".gz");
        bool readArchive = !File.Exists(path) && archive.Exists;
        if (readArchive != compressed)
        {
            Reset();
            tail = new FileTail(path, fromStart: true);
            archiveLength = null;
            compressed = readArchive;
        }
        if (readArchive)
        {
            if (archiveLength != archive.Length || archiveWriteTime != archive.LastWriteTimeUtc)
            {
                Reset();
                foreach (var line in RolloutUsage.CompleteLines(archive.FullName)) read(line);
                archiveLength = archive.Length;
                archiveWriteTime = archive.LastWriteTimeUtc;
            }
        }
        else tail.Read(read, Reset);

        var result = new TurnSnapshot[order.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = order[result.Length - 1 - i].Snapshot();
        return result;
    }

    private void Reset()
    {
        turns.Clear();
        order.Clear();
        active = null;
        previousTotal = null;
        latestQuota = TurnQuotaReadings.Empty;
        hasMetadata = false;
        inheritedEnd = null;
        forkedAt = null;
    }

    private void Apply(string line)
    {
        // Match telemetry near the JSON envelope so occurrences inside messages and tool output are ignored.
        var prefix = line.Length > 512 ? line.Substring(0, 512) : line;
        if (!Has(prefix, "session_meta") && !Has(prefix, "turn_context") && !Has(prefix, "token_usage_record") &&
            !Has(prefix, "token_count") && !Has(prefix, "task_started") && !Has(prefix, "task_complete") &&
            !Has(prefix, "turn_started") && !Has(prefix, "turn_complete") && !Has(prefix, "turn_aborted") &&
            !Has(prefix, "thread_rolled_back") &&
            !(Has(prefix, "item_completed") && (Has(prefix, "AgentMessage") || Has(prefix, "Reasoning") || Has(prefix, "Plan"))) &&
            !(Has(prefix, "response_item") && (Has(prefix, "function_call") || Has(prefix, "custom_tool_call") ||
                Has(prefix, "web_search_call")))) return;
        var record = Data.TryParse(line);
        var payload = record.Object("payload");
        if (payload == null) return;
        var kind = record.Text("type");
        if (kind == "session_meta")
        {
            if (hasMetadata) return;
            hasMetadata = true;
            inheritedEnd = payload.Integer("forked_from_ordinal_exclusive");
            DateTimeOffset started;
            if (payload.Text("forked_from_id") != null && TryTime(payload.Text("timestamp"), out started)) forkedAt = started;
            return;
        }

        DateTimeOffset at;
        if (!TryTime(record.Text("timestamp"), out at)) return;
        bool inherited = record.Integer("ordinal") < inheritedEnd || at < forkedAt;
        if (kind == "event_msg" && payload.Text("type") == "token_count")
        {
            CountLegacy(payload.Object("info"), at, inherited);
            if (!inherited)
            {
                var quota = TurnQuotaReadings.Read(payload.Object("rate_limits"), at);
                if (quota != TurnQuotaReadings.Empty)
                {
                    latestQuota = latestQuota.With(quota);
                    if (active != null) active.ObserveQuota(quota, at);
                }
            }
            return;
        }
        if (inherited) return;

        string id = payload.Text("turn_id");
        switch (kind)
        {
            case "turn_context":
                if (!string.IsNullOrEmpty(id)) Activate(id, at);
                if (active == null) return;
                active.Model = payload.Text("model") ?? active.Model;
                active.Effort = payload.Text("effort") ?? active.Effort;
                active.Changed();
                break;
            case "token_usage_record":
                var recordedThread = payload.Text("thread_id");
                if (string.IsNullOrEmpty(id) || (recordedThread != null &&
                    !string.Equals(threadId, recordedThread, StringComparison.OrdinalIgnoreCase))) return;
                var usage = TokenCount.Read(payload.Object("usage"));
                if (usage.Total.GetValueOrDefault() <= 0 && usage.Input.GetValueOrDefault() <= 0 &&
                    usage.Output.GetValueOrDefault() <= 0) return;
                GetTurn(id, at).AddRequest(payload, usage, at);
                break;
            case "response_item":
                var item = payload.Text("type");
                if (active != null && (item == "function_call" || item == "custom_tool_call" || item == "web_search_call"))
                    active.Speed.ObserveToolArguments(at);
                break;
            case "event_msg":
                ApplyEvent(payload, id, at);
                break;
        }
    }

    private void ApplyEvent(Json payload, string id, DateTimeOffset at)
    {
        switch (payload.Text("type"))
        {
            case "task_started":
            case "turn_started":
                if (string.IsNullOrEmpty(id)) id = "legacy-" + (order.Count + 1).ToString(CultureInfo.InvariantCulture);
                Activate(id, at);
                if (!active.Started.HasValue)
                {
                    active.Started = at;
                    active.Speed.ObserveEvent(payload);
                    active.Changed();
                }
                break;
            case "task_complete":
            case "turn_complete":
            case "turn_aborted":
                var completed = string.IsNullOrEmpty(id) ? active : GetTurn(id, at);
                if (completed == null) return;
                completed.Ended = at;
                completed.Interrupted = payload.Text("type") == "turn_aborted";
                completed.Speed.ObserveEvent(payload);
                completed.Changed();
                if (active == completed) active = null;
                break;
            case "item_completed":
                Turn timed;
                if (!string.IsNullOrEmpty(id) && turns.TryGetValue(id, out timed)) timed.Speed.ObserveEvent(payload);
                break;
            case "thread_rolled_back":
                int count = (int)Math.Max(0, Math.Min(order.Count, payload.Integer("num_turns").GetValueOrDefault()));
                if (count == 0) return;
                int first = order.Count - count;
                for (int i = first; i < order.Count; i++) turns.Remove(order[i].Id);
                order.RemoveRange(first, count);
                active = null;
                break;
        }
    }

    private void CountLegacy(Json info, DateTimeOffset at, bool inherited)
    {
        var counts = TokenCount.Read(info.Object("total_token_usage"));
        if (!counts.Total.HasValue) return;
        var delta = counts.Since(previousTotal);
        if (!delta.Total.HasValue && info.Object("last_token_usage").Integer("total_tokens") == counts.Total)
            delta = counts;
        previousTotal = counts;
        if (inherited || active == null || active.HasRequests || delta.Total.GetValueOrDefault() <= 0) return;
        active.AddLegacy(delta, at);
        active.Speed.ObserveLegacyCount(info, at);
    }

    private Turn GetTurn(string id, DateTimeOffset at)
    {
        Turn turn;
        if (!turns.TryGetValue(id, out turn))
        {
            turn = new Turn(id, order.Count + 1, at);
            turns.Add(id, turn);
            order.Add(turn);
        }
        return turn;
    }

    private void Activate(string id, DateTimeOffset at)
    {
        active = GetTurn(id, at);
        active.SetQuotaBaseline(latestQuota);
    }

    private static bool Has(string value, string kind)
    {
        return value.IndexOf("\"" + kind + "\"", StringComparison.Ordinal) >= 0;
    }

    private static bool TryTime(string value, out DateTimeOffset at)
    {
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out at);
    }

    private sealed class Turn
    {
        public readonly string Id;
        private readonly int number;
        private readonly DateTimeOffset firstSeen;
        private readonly HashSet<string> responseIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<TurnRequest> requests = new List<TurnRequest>();
        private TokenCount exact;
        private TokenCount legacy;
        private TurnSnapshot snapshot;
        private TurnQuotaReadings beforeQuota;
        private TurnQuotaReadings afterQuota = TurnQuotaReadings.Empty;
        private DateTimeOffset? firstUsageAt;
        private DateTimeOffset? lastUsageAt;
        public DateTimeOffset? Started;
        public DateTimeOffset? Ended;
        public bool Interrupted;
        public string Model;
        public string Effort;
        public readonly OutputSpeed Speed = new OutputSpeed();
        public bool HasRequests { get { return requests.Count != 0; } }

        public Turn(string id, int number, DateTimeOffset at)
        {
            Id = id;
            this.number = number;
            firstSeen = at;
        }

        public void AddRequest(Json payload, TokenCount usage, DateTimeOffset at)
        {
            var response = payload.Text("response_id");
            if (!string.IsNullOrEmpty(response) && !responseIds.Add(response)) return;
            Speed.ObserveResponse(payload, at);
            var timing = Speed.Latest;
            if (timing != null && (timing.TextOnly || timing.RecordedAt != at || Speed.LastSampleTooShort)) timing = null;
            requests.Add(new TurnRequest(usage, at, payload.Text("model") ?? Model, timing));
            exact = exact == null ? usage : exact.Plus(usage);
            RecordUsageTime(at);
        }

        public void AddLegacy(TokenCount counts, DateTimeOffset at)
        {
            legacy = legacy == null ? counts : legacy.Plus(counts);
            RecordUsageTime(at);
        }

        private void RecordUsageTime(DateTimeOffset at)
        {
            if (!firstUsageAt.HasValue || at < firstUsageAt.Value) firstUsageAt = at;
            if (!lastUsageAt.HasValue || at > lastUsageAt.Value) lastUsageAt = at;
            Changed();
        }

        public void SetQuotaBaseline(TurnQuotaReadings prior)
        {
            if (beforeQuota == null && !firstUsageAt.HasValue && !Ended.HasValue) beforeQuota = prior;
        }

        public void ObserveQuota(TurnQuotaReadings readings, DateTimeOffset at)
        {
            if (Ended.HasValue) return;
            if (!firstUsageAt.HasValue)
                beforeQuota = (beforeQuota ?? TurnQuotaReadings.Empty).With(readings);
            else if (at >= lastUsageAt)
                afterQuota = afterQuota.With(readings);
            else return;
            Changed();
        }

        public void Changed() { snapshot = null; }

        public TurnSnapshot Snapshot()
        {
            if (snapshot == null)
            {
                var before = beforeQuota ?? TurnQuotaReadings.Empty;
                snapshot = new TurnSnapshot(Id, number, Started ?? firstSeen, Ended - Started, Started.HasValue && !Ended.HasValue,
                    Interrupted, Model, Effort, exact ?? legacy, requests.ToArray(),
                    ObservedQuotaChange.Compare(before.FiveHour, afterQuota.FiveHour, firstUsageAt, lastUsageAt, Ended),
                    QuotaGap.Find(before.FiveHour, afterQuota.FiveHour, Started, firstUsageAt, lastUsageAt, Ended),
                    ObservedQuotaChange.Compare(before.Weekly, afterQuota.Weekly, firstUsageAt, lastUsageAt, Ended),
                    QuotaGap.Find(before.Weekly, afterQuota.Weekly, Started, firstUsageAt, lastUsageAt, Ended));
            }
            return snapshot;
        }
    }
}

internal sealed class TurnSnapshot
{
    public readonly string Id;
    public readonly int Number;
    public readonly DateTimeOffset At;
    public readonly TimeSpan? Duration;
    public readonly bool Running;
    public readonly bool Interrupted;
    public readonly string Model;
    public readonly string Effort;
    public readonly TokenCount Tokens;
    public readonly TurnRequest[] Requests;
    public readonly double? OutputRate;
    public readonly ObservedQuotaChange FiveHourChange;
    public readonly QuotaGap FiveHourGap;
    public readonly ObservedQuotaChange WeeklyChange;
    public readonly QuotaGap WeeklyGap;

    public TurnSnapshot(string id, int number, DateTimeOffset at, TimeSpan? duration, bool running,
        bool interrupted, string model, string effort, TokenCount tokens, TurnRequest[] requests,
        ObservedQuotaChange fiveHourChange, QuotaGap fiveHourGap, ObservedQuotaChange weeklyChange, QuotaGap weeklyGap)
    {
        Id = id;
        Number = number;
        At = at;
        Duration = duration >= TimeSpan.Zero ? duration : null;
        Running = running;
        Interrupted = interrupted;
        Model = model;
        Effort = effort;
        Tokens = tokens;
        Requests = requests;
        FiveHourChange = fiveHourChange;
        FiveHourGap = fiveHourGap;
        WeeklyChange = weeklyChange;
        WeeklyGap = weeklyGap;
        var samples = requests.Where(request => request.Timing != null).Select(request => request.Timing).ToArray();
        if (samples.Length > 0) OutputRate = samples.Sum(sample => (double)sample.Tokens) / samples.Sum(sample => sample.Elapsed.TotalSeconds);
    }
}

internal sealed class TurnRequest
{
    public readonly TokenCount Tokens;
    public readonly DateTimeOffset At;
    public readonly string Model;
    public readonly OutputSpeedSample Timing;

    public TurnRequest(TokenCount tokens, DateTimeOffset at, string model, OutputSpeedSample timing)
    {
        Tokens = tokens;
        At = at;
        Model = model;
        Timing = timing;
    }
}
