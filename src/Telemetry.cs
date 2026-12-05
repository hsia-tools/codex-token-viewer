using System;
using System.IO;
using System.Linq;
using Json = System.Collections.Generic.Dictionary<string, object>;

internal sealed class ThreadInfo
{
    public string Id { get; private set; }
    public string Name { get; private set; }
    public string Model { get; private set; }
    public string Effort { get; private set; }
    public string Rollout { get; private set; }

    public static ThreadInfo Read(Json thread)
    {
        var id = thread.Text("id");
        if (string.IsNullOrWhiteSpace(id) || thread.Text("parentThreadId") != null || thread.Object("source").Get("subAgent") != null)
            return null;
        return new ThreadInfo {
            Id = id, Name = thread.Text("name"), Model = thread.Text("model"),
            Effort = thread.Text("reasoningEffort"), Rollout = ReadRolloutPath(thread.Text("path"), id)
        };
    }

    private static string ReadRolloutPath(string path, string id)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            var root = Path.GetPathRoot(path);
            if (root == null || root.Length < 3 ||
                !Path.GetFileName(path).EndsWith("-" + id + ".jsonl", StringComparison.OrdinalIgnoreCase))
                return null;
            return Path.GetFullPath(path);
        }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (PathTooLongException) { return null; }
    }

}

internal sealed class WeeklyQuota
{
    public double Remaining { get; private set; }
    public DateTimeOffset? ResetsAt { get; private set; }

    public static WeeklyQuota Read(Json result)
    {
        var bucket = result.Object("rateLimitsByLimitId").Object("codex");
        if (bucket == null)
        {
            bucket = result.Object("rateLimits");
            var limitId = bucket.Text("limitId");
            if (limitId != null && limitId != "codex") return null;
        }
        var window = new[] { bucket.Object("primary"), bucket.Object("secondary") }
            .FirstOrDefault(value => value.Integer("windowDurationMins") == 10080);
        var used = window.Number("usedPercent");
        if (!used.HasValue || double.IsNaN(used.Value)) return null;
        return new WeeklyQuota {
            Remaining = Math.Max(0, Math.Min(100, 100 - used.Value)), ResetsAt = Data.Unix(window.Integer("resetsAt"))
        };
    }
}

internal sealed class TokenCount
{
    public long? Input { get; private set; }
    public long? Cached { get; private set; }
    public long? CacheWrite { get; private set; }
    public long? Output { get; private set; }
    public long? Reasoning { get; private set; }
    public long? Total { get; private set; }
    public long? NewInput { get { return Input.HasValue && Cached.HasValue ? (long?)Math.Max(0, Input.Value - Cached.Value) : null; } }
    public double? CacheHitRate
    {
        get
        {
            if (Input.GetValueOrDefault() <= 0 || !Cached.HasValue || Cached.Value < 0 || Cached.Value > Input.Value)
                return null;
            return (double)Cached.Value / Input.Value;
        }
    }

    public static TokenCount Read(Json fields)
    {
        return new TokenCount {
            Input = fields.Integer("input_tokens"), Cached = fields.Integer("cached_input_tokens"),
            CacheWrite = fields.Integer("cache_write_input_tokens"), Output = fields.Integer("output_tokens"),
            Reasoning = fields.Integer("reasoning_output_tokens"), Total = fields.Integer("total_tokens")
        };
    }
}

internal sealed class UsageSnapshot
{
    public TokenCount Last = new TokenCount();
    public TokenCount Total = new TokenCount();
    public string Model;
    public string Effort;
    public long? Window;
    public DateTimeOffset? ObservedAt;
    public readonly OutputSpeed Speed = new OutputSpeed();
}

internal sealed class UsageTail
{
    private readonly FileTail tail;
    private UsageSnapshot data = new UsageSnapshot();

    public UsageTail(string path) { tail = new FileTail(path); }

    public UsageSnapshot Read()
    {
        tail.Read(Apply, delegate { data = new UsageSnapshot(); });
        return data;
    }

    private void Apply(string line)
    {
        if (!Has(line, "turn_context") && !Has(line, "token_usage_record") && !Has(line, "token_count") &&
            !Has(line, "task_started") && !Has(line, "task_complete") && !Has(line, "turn_started") &&
            !Has(line, "turn_complete") && !Has(line, "turn_aborted") &&
            !(Has(line, "item_completed") && (Has(line, "AgentMessage") || Has(line, "Reasoning") || Has(line, "Plan"))) &&
            !(Has(line, "response_item") && (Has(line, "function_call") || Has(line, "custom_tool_call") || Has(line, "web_search_call")))) return;
        Json record;
        try { record = Data.Parse(line.TrimStart('\ufeff')); }
        catch (ArgumentException) { return; }
        catch (InvalidOperationException) { return; }
        var payload = record.Object("payload");
        if (record.Text("type") == "turn_context")
        {
            data.Model = payload.Text("model") ?? data.Model;
            data.Effort = payload.Text("effort");
        }
        DateTimeOffset timestamp;
        bool dated = DateTimeOffset.TryParse(record.Text("timestamp"), out timestamp);
        if (record.Text("type") == "token_usage_record" && dated)
            data.Speed.ObserveResponse(payload, timestamp);
        if (record.Text("type") == "response_item" && dated)
        {
            var kind = payload.Text("type");
            if (kind == "function_call" || kind == "custom_tool_call" || kind == "web_search_call")
                data.Speed.ObserveToolArguments(timestamp);
        }
        if (record.Text("type") != "event_msg") return;
        data.Speed.ObserveEvent(payload);
        if (payload.Text("type") != "token_count") return;
        var info = payload.Object("info");
        if (info == null) return;
        data.Last = TokenCount.Read(info.Object("last_token_usage"));
        data.Total = TokenCount.Read(info.Object("total_token_usage"));
        data.Window = info.Integer("model_context_window");
        if (dated)
        {
            data.ObservedAt = timestamp;
            data.Speed.ObserveLegacyCount(info, timestamp);
        }
    }

    private static bool Has(string line, string value) { return line.IndexOf("\"" + value + "\"", StringComparison.Ordinal) >= 0; }
}
