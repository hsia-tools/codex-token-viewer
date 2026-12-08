using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

internal sealed class UsageHistory
{
    internal const int MaxDays = 30;
    private readonly string home;
    private Dictionary<string, CachedRollout> cache = new Dictionary<string, CachedRollout>(StringComparer.OrdinalIgnoreCase);

    public UsageHistory(string home) { this.home = home; }

    public static string CodexHome()
    {
        var configured = Environment.GetEnvironmentVariable("CODEX_HOME");
        return string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex") : configured;
    }

    public HistorySnapshot Read(DateTime today, CancellationToken cancellation)
    {
        var result = new HistorySnapshot(today);
        var nextCache = new Dictionary<string, CachedRollout>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var earliest = today.Date.AddDays(1 - MaxDays);
        foreach (var folder in new[] { "sessions", "archived_sessions" })
        {
            try
            {
                foreach (var path in Directory.EnumerateFiles(Path.Combine(home, folder), "rollout-*.jsonl*",
                    SearchOption.AllDirectories))
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (!path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase) &&
                        !path.EndsWith(".jsonl.gz", StringComparison.OrdinalIgnoreCase)) continue;
                    var file = new FileInfo(path);
                    if (file.LastWriteTime < earliest) continue;
                    CachedRollout stored;
                    cache.TryGetValue(path, out stored);
                    try
                    {
                        long length = file.Length;
                        var written = file.LastWriteTimeUtc;
                        if (stored == null || stored.Length != length || stored.Written != written)
                            stored = new CachedRollout(length, written, RolloutUsage.Read(path, true, cancellation));
                    }
                    catch (IOException) { result.Partial = true; }
                    catch (InvalidDataException) { result.Partial = true; }
                    catch (UnauthorizedAccessException) { result.Partial = true; }
                    if (stored == null) continue;
                    nextCache[path] = stored;
                    foreach (var entry in stored.Log.Entries)
                    {
                        if (entry.Day < earliest || entry.Day > today.Date ||
                            (entry.Id != null && !seen.Add(entry.Id))) continue;
                        result.Entries.Add(entry);
                    }
                }
            }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { result.Partial = true; }
            catch (UnauthorizedAccessException) { result.Partial = true; }
            catch (ArgumentException) { result.Partial = true; }
            catch (NotSupportedException) { result.Partial = true; }
        }
        cache = nextCache;
        return result;
    }

    private sealed class CachedRollout
    {
        public readonly long Length;
        public readonly DateTime Written;
        public readonly RolloutUsage Log;

        public CachedRollout(long length, DateTime written, RolloutUsage log)
        {
            Length = length;
            Written = written;
            Log = log;
        }
    }
}

internal sealed class HistorySnapshot
{
    public readonly DateTime Today;
    public readonly List<HistoryEntry> Entries = new List<HistoryEntry>();
    public bool Partial;

    public HistorySnapshot(DateTime today) { Today = today.Date; }
}

internal sealed class HistoryEntry
{
    public readonly DateTime Day;
    public readonly string Id;
    public readonly string Model;
    public readonly UsageAmount Amount;

    public HistoryEntry(DateTimeOffset at, string id, string model, UsageAmount amount)
    {
        Day = at.LocalDateTime.Date;
        Id = id;
        Model = model ?? "";
        Amount = amount;
    }
}

internal sealed class UsageAmount
{
    public readonly long Total;
    public readonly long? Input;
    public readonly long? Cached;

    private UsageAmount(long total, long? input, long? cached)
    {
        Total = total;
        Input = input;
        Cached = cached >= 0 && cached <= input ? cached : null;
    }

    public static UsageAmount Read(TokenCount counts)
    {
        var input = counts.Input >= 0 ? counts.Input : null;
        var total = counts.Total ?? (input + counts.Output);
        return total >= 0 ? new UsageAmount(total.Value, input, counts.Cached) : null;
    }

    public UsageAmount Since(UsageAmount previous)
    {
        return previous == null ? this : new UsageAmount(Total - previous.Total, Input - previous.Input, Cached - previous.Cached);
    }
}

internal sealed class RolloutUsage
{
    private static readonly Regex Header = new Regex(
        @"^\s*\{\s*""timestamp""\s*:\s*""([^""]+)""[^{}]{0,160}?""type""\s*:\s*""([^""]+)""\s*,\s*""payload""\s*:\s*\{",
        RegexOptions.CultureInvariant);
    private static readonly Regex UsageEvent = new Regex(@"""type""\s*:\s*""token_count""", RegexOptions.CultureInvariant);
    private static readonly Regex CompactEvent = new Regex(@"""type""\s*:\s*""context_compacted""", RegexOptions.CultureInvariant);
    public readonly List<HistoryEntry> Entries = new List<HistoryEntry>();
    public DateTimeOffset[] RecentCompactions { get; private set; }

    public static RolloutUsage Read(string path, bool includeUsage, CancellationToken cancellation)
    {
        var log = new RolloutUsage();
        var compactions = new List<DateTimeOffset>();
        var legacyCompactions = new List<DateTimeOffset>();
        string threadId = null;
        string model = null;
        long? inheritedEnd = null;
        DateTimeOffset? forkedAt = null;
        UsageAmount previous = null;
        bool hasResponses = false;
        foreach (var line in CompleteLines(path))
        {
            cancellation.ThrowIfCancellationRequested();
            // Inspect only the envelope of non-telemetry lines. Compaction bodies can contain megabytes of transcript.
            var envelope = line.Length <= 512 ? line : line.Substring(0, 512);
            var header = Header.Match(envelope);
            if (!header.Success) continue;
            var kind = header.Groups[2].Value;
            if (kind == "compacted" || (kind == "event_msg" && CompactEvent.IsMatch(envelope, header.Length)))
            {
                DateTimeOffset compactedAt;
                if (line.EndsWith("}", StringComparison.Ordinal) && TryReadTime(header.Groups[1].Value, out compactedAt))
                    (kind == "compacted" ? compactions : legacyCompactions).Add(compactedAt);
                continue;
            }
            if (!includeUsage || (kind != "session_meta" && kind != "turn_context" && kind != "token_usage_record" &&
                (kind != "event_msg" || !UsageEvent.IsMatch(envelope, header.Length)))) continue;

            var record = Data.TryParse(line);
            var payload = record.Object("payload");
            if (payload == null) continue;
            if (kind == "session_meta")
            {
                if (threadId != null) continue;
                threadId = payload.Text("id");
                inheritedEnd = payload.Integer("forked_from_ordinal_exclusive");
                DateTimeOffset started;
                if (payload.Text("forked_from_id") != null && TryReadTime(payload.Text("timestamp"), out started))
                    forkedAt = started;
                continue;
            }

            DateTimeOffset at;
            if (!TryReadTime(record.Text("timestamp"), out at)) continue;
            bool inherited = record.Integer("ordinal") < inheritedEnd || at < forkedAt;
            if (kind == "turn_context")
            {
                if (!inherited) model = payload.Text("model");
                continue;
            }
            if (kind == "token_usage_record")
            {
                var responseThread = payload.Text("thread_id");
                if (inherited || (threadId != null && responseThread != null &&
                    !string.Equals(threadId, responseThread, StringComparison.OrdinalIgnoreCase))) continue;
                var usage = UsageAmount.Read(TokenCount.Read(payload.Object("usage")));
                if (usage == null) continue;
                hasResponses = true;
                var response = payload.Text("response_id");
                var id = string.IsNullOrEmpty(response) ? null : "response/" + (responseThread ?? threadId) + "/" + response;
                if (usage.Total > 0)
                    log.Entries.Add(new HistoryEntry(at, id, payload.Text("model") ?? model, usage));
                continue;
            }

            // Current Codex emits the response record before its cumulative token_count notification.
            // After the first usable response record, its per-response usage is authoritative for this rollout.
            if (hasResponses || payload.Text("type") != "token_count") continue;
            var info = payload.Object("info");
            var cumulative = UsageAmount.Read(TokenCount.Read(info.Object("total_token_usage")));
            if (cumulative == null) continue;
            var delta = cumulative.Since(previous);
            previous = cumulative;
            if (inherited || delta.Total <= 0) continue;
            var key = threadId == null ? null : "count/" + threadId + "/" +
                at.UtcTicks.ToString(CultureInfo.InvariantCulture) + "/" + cumulative.Total.ToString(CultureInfo.InvariantCulture);
            log.Entries.Add(new HistoryEntry(at, key, model, delta));
        }
        log.RecentCompactions = (compactions.Count > 0 ? compactions : legacyCompactions)
            .Distinct().OrderByDescending(at => at).Take(5).ToArray();
        return log;
    }

    private static bool TryReadTime(string value, out DateTimeOffset at)
    {
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out at);
    }

    internal static IEnumerable<string> CompleteLines(string path)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536))
        {
            bool compressed = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);
            using (var reader = new StreamReader(compressed ? (Stream)new GZipStream(file, CompressionMode.Decompress) : file))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (!compressed && reader.EndOfStream)
                    {
                        // The read buffer is exhausted, so the file position is at the end of this line.
                        file.Seek(-1, SeekOrigin.Current);
                        if (file.ReadByte() != '\n') yield break;
                    }
                    yield return line;
                }
            }
        }
    }
}
