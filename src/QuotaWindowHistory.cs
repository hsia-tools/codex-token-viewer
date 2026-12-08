using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

internal sealed class QuotaWindowHistory
{
    private static readonly Func<QuotaObservation, DateTimeOffset> CompletedAt = reading => reading.At;
    private static readonly Func<QuotaObservation, DateTimeOffset> RequestedAt = reading => reading.RequestedAt;
    private readonly string path;
    private readonly List<QuotaObservation> completed = new List<QuotaObservation>();
    private readonly List<QuotaObservation> requested = new List<QuotaObservation>();
    private readonly Queue<QuotaObservation> pending = new Queue<QuotaObservation>();

    public QuotaWindowHistory(string path)
    {
        this.path = path;
        try
        {
            foreach (string line in File.ReadLines(path))
            {
                var reading = Read(line);
                if (reading != null) completed.Add(reading);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        requested.AddRange(completed);
        completed.Sort((first, second) => first.At.CompareTo(second.At));
        requested.Sort((first, second) => first.RequestedAt.CompareTo(second.RequestedAt));
    }

    public int Count { get { return completed.Count; } }

    public void Record(QuotaWindow window, DateTimeOffset requestedAt, DateTimeOffset readAt)
    {
        var reading = QuotaObservation.FromPoll(window, requestedAt, readAt);
        if (reading != null)
        {
            completed.Insert(Boundary(completed, CompletedAt, reading.At, true), reading);
            requested.Insert(Boundary(requested, RequestedAt, reading.RequestedAt, true), reading);
            pending.Enqueue(reading);
        }
        if (pending.Count != 0) Save();
    }

    public QuotaObservation Before(DateTimeOffset at)
    {
        int index = Boundary(completed, CompletedAt, at, true) - 1;
        return index < 0 ? null : completed[index];
    }

    public QuotaObservation After(DateTimeOffset at)
    {
        int index = Boundary(requested, RequestedAt, at, false);
        return index == requested.Count ? null : requested[index];
    }

    private static int Boundary(List<QuotaObservation> readings, Func<QuotaObservation, DateTimeOffset> time,
        DateTimeOffset at, bool includeEqual)
    {
        int low = 0;
        int high = readings.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            int comparison = time(readings[middle]).CompareTo(at);
            if (comparison < 0 || (includeEqual && comparison == 0)) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private static QuotaObservation Read(string line)
    {
        var fields = Data.TryParse(line);
        DateTimeOffset requestedAt, readAt, resetsAt;
        if (!TryTime(fields.Text("requestedAt"), out requestedAt) ||
            !TryTime(fields.Text("readAt"), out readAt) ||
            !TryTime(fields.Text("resetsAt"), out resetsAt)) return null;
        return QuotaObservation.FromPoll(fields.Number("remaining"), requestedAt, readAt, resetsAt);
    }

    private static bool TryTime(string value, out DateTimeOffset timestamp)
    {
        return DateTimeOffset.TryParseExact(value, "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp);
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                if (file.Length > 0)
                {
                    file.Seek(-1, SeekOrigin.End);
                    // Isolate an unfinished line left by a failed write or interrupted process.
                    if (file.ReadByte() != '\n') file.WriteByte((byte)'\n');
                }
                while (pending.Count != 0)
                {
                    var reading = pending.Peek();
                    var line = Data.Encode(new {
                        requestedAt = reading.RequestedAt.ToString("o", CultureInfo.InvariantCulture),
                        readAt = reading.At.ToString("o", CultureInfo.InvariantCulture),
                        resetsAt = reading.ResetsAt.ToString("o", CultureInfo.InvariantCulture),
                        remaining = reading.Remaining
                    });
                    var bytes = Encoding.UTF8.GetBytes(line + "\n");
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                    pending.Dequeue();
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

// Owned by the dispatcher and shared by overlays within the viewer process.
internal sealed class AccountQuotaHistory
{
    public readonly QuotaWindowHistory FiveHour;
    public readonly QuotaWindowHistory Weekly;

    public AccountQuotaHistory() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexTokenViewer")) { }

    internal AccountQuotaHistory(string directory)
    {
        FiveHour = new QuotaWindowHistory(Path.Combine(directory, "five-hour-quota.jsonl"));
        Weekly = new QuotaWindowHistory(Path.Combine(directory, "weekly-quota.jsonl"));
    }

    public int Count { get { return FiveHour.Count + Weekly.Count; } }

    public void Record(AccountQuota quota, DateTimeOffset requestedAt, DateTimeOffset readAt)
    {
        FiveHour.Record(quota.FiveHour, requestedAt, readAt);
        Weekly.Record(quota.Weekly, requestedAt, readAt);
    }
}
