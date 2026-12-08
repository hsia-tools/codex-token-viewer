using System;
using Json = System.Collections.Generic.Dictionary<string, object>;

internal sealed class OutputSpeedSample
{
    public double Rate { get { return Tokens / Elapsed.TotalSeconds; } }
    public long Tokens { get; private set; }
    public TimeSpan Elapsed { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }
    public bool TextOnly { get; private set; }

    public OutputSpeedSample(long tokens, TimeSpan elapsed, DateTimeOffset recordedAt, bool textOnly)
    {
        Tokens = tokens;
        Elapsed = elapsed;
        RecordedAt = recordedAt;
        TextOnly = textOnly;
    }
}

internal sealed class OutputSpeed
{
    internal const int MinimumSampleMilliseconds = 200;
    private bool active;
    private bool hasLifecycle;
    private bool hasResponseRecords;
    private string turnId;
    private string lastResponseId;
    private long? lastOutputTotal;
    private DateTimeOffset? firstOutput;
    private DateTimeOffset? lastOutput;
    private DateTimeOffset? responseAt;
    private OutputSpeedSample sample;

    public bool IsActive { get { return active; } }
    public OutputSpeedSample Latest { get { return sample; } }
    public bool LastSampleTooShort { get; private set; }

    public void ObserveEvent(Json payload)
    {
        string eventTurn = payload.Text("turn_id");
        switch (payload.Text("type"))
        {
            case "task_started":
            case "turn_started":
                Begin(eventTurn);
                hasLifecycle = true;
                return;
            case "task_complete":
            case "turn_complete":
            case "turn_aborted":
                if (IsCurrentTurn(eventTurn)) active = false;
                hasLifecycle = true;
                return;
            case "item_completed":
                ObserveModelItem(payload, eventTurn);
                return;
        }
    }

    public void ObserveToolArguments(DateTimeOffset at)
    {
        // This response item marks generated arguments, before the separately logged tool execution.
        if (active && firstOutput.HasValue && at >= firstOutput.Value && (!lastOutput.HasValue || at > lastOutput.Value))
            lastOutput = at;
    }

    public void ObserveResponse(Json payload, DateTimeOffset at)
    {
        if (!active || !IsCurrentTurn(payload.Text("turn_id"))) return;
        string id = payload.Text("response_id");
        if (id != null && id == lastResponseId) return;
        lastResponseId = id;
        hasResponseRecords = true;
        FinishResponse(payload.Object("usage").Integer("output_tokens"), at);
    }

    public void ObserveLegacyCount(Json info, DateTimeOffset at)
    {
        var total = info.Object("total_token_usage").Integer("output_tokens");
        bool repeated = total.HasValue && total == lastOutputTotal;
        lastOutputTotal = total;
        if (active && !hasResponseRecords && !repeated) FinishResponse(info.Object("last_token_usage").Integer("output_tokens"), at);
    }

    private bool IsCurrentTurn(string id) { return turnId == null || id == null || id == turnId; }

    private void Begin(string id)
    {
        active = true;
        turnId = id;
        hasResponseRecords = false;
        lastResponseId = null;
        responseAt = null;
        firstOutput = null;
        lastOutput = null;
        LastSampleTooShort = false;
    }

    private void ObserveModelItem(Json payload, string eventTurn)
    {
        var kind = payload.Object("item").Text("type");
        if (kind != "AgentMessage" && kind != "Reasoning" && kind != "Plan") return;
        var start = Milliseconds(payload.Integer("started_at_ms"));
        var end = Milliseconds(payload.Integer("completed_at_ms"));
        if (!start.HasValue || !end.HasValue || end < start) return;
        // Loading a bounded file tail can begin in the middle of an already running turn.
        if (!active && !hasLifecycle && eventTurn != null) Begin(eventTurn);
        if (!active || !IsCurrentTurn(eventTurn) || (responseAt.HasValue && end <= responseAt.Value)) return;
        if (responseAt.HasValue && start < responseAt.Value) start = responseAt;
        if (!firstOutput.HasValue || start < firstOutput) firstOutput = start;
        if (!lastOutput.HasValue || end > lastOutput) lastOutput = end;
        if (kind == "AgentMessage")
            RecordSample(payload.Integer("content_token_count"), end.Value - start.Value, end.Value, true);
    }

    private void FinishResponse(long? output, DateTimeOffset at)
    {
        TimeSpan? elapsed = firstOutput.HasValue && lastOutput.HasValue
            ? (lastOutput.Value < at ? lastOutput.Value : at) - firstOutput.Value : (TimeSpan?)null;
        RecordSample(output, elapsed, at, false);
        responseAt = at;
        firstOutput = null;
        lastOutput = null;
    }

    private void RecordSample(long? output, TimeSpan? elapsed, DateTimeOffset at, bool textOnly)
    {
        if (output.GetValueOrDefault() <= 0 || !elapsed.HasValue || elapsed.Value < TimeSpan.Zero ||
            (sample != null && at < sample.RecordedAt)) return;

        LastSampleTooShort = elapsed.Value.TotalMilliseconds < MinimumSampleMilliseconds;
        if (!LastSampleTooShort)
            sample = new OutputSpeedSample(output.Value, elapsed.Value, at, textOnly);
    }

    private static DateTimeOffset? Milliseconds(long? value)
    {
        if (!value.HasValue || value.Value <= 0) return null;
        try { return DateTimeOffset.FromUnixTimeMilliseconds(value.Value); }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}
