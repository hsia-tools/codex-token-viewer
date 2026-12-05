using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class DesktopFocus
{
    private const string RouteMarker = "IAB_LIFECYCLE received browser sidebar owner sync";
    private const string ActivityMarker = "thread_stream_view_activity_changed";
    private const string LogPrefix = "codex-desktop-";
    private static readonly Regex OwnerRoute = new Regex(@"(?:^|\s)ownerRoutePath=(?<value>/[^\s?#]*)", RegexOptions.CultureInvariant);
    private static readonly Regex Conversation = new Regex(@"(?:^|\s)conversationId=(?<value>[0-9a-fA-F-]{36})(?=\s|$)", RegexOptions.CultureInvariant);
    private static readonly Regex Active = new Regex(@"(?:^|\s)active=true(?=\s|$)", RegexOptions.CultureInvariant);
    private static readonly Regex Hidden = new Regex(@"(?:^|\s)rendererWindow(?:Is)?Visible=false(?=\s|$)", RegexOptions.CultureInvariant);

    private readonly string[] roots;
    private readonly Dictionary<string, FileTail> readers = new Dictionary<string, FileTail>(StringComparer.OrdinalIgnoreCase);
    private DateTime nextDiscover;
    private DateTimeOffset lastEvent;
    private bool lastEventIsRoute;
    private string instance;
    private string id;

    public DesktopFocus() : this(LogRoots()) { }
    internal DesktopFocus(IEnumerable<string> logRoots) { roots = logRoots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); }

    public string Read()
    {
        if (DateTime.UtcNow >= nextDiscover) Discover();
        foreach (FileTail reader in readers.Values)
        {
            try { reader.Read(Apply); }
            catch (IOException) { } // Rotation can remove a file between discovery and opening.
            catch (UnauthorizedAccessException) { }
        }
        return id;
    }

    private void Discover()
    {
        nextDiscover = DateTime.UtcNow.AddSeconds(4);
        var today = DateTime.Today;
        var dates = new[] { today, today.AddDays(-1), DateTime.UtcNow.Date }.Distinct();
        var files = new List<FileInfo>();
        foreach (string root in roots)
        {
            foreach (DateTime date in dates)
            {
                var folder = Path.Combine(root, date.ToString("yyyy", CultureInfo.InvariantCulture),
                    date.ToString("MM", CultureInfo.InvariantCulture), date.ToString("dd", CultureInfo.InvariantCulture));
                try { files.AddRange(new DirectoryInfo(folder).GetFiles(LogPrefix + "*.log")); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        var newest = files.OrderByDescending(file => file.CreationTimeUtc).FirstOrDefault();
        string launch = newest == null ? null : LaunchId(newest);
        if (launch != instance)
        {
            instance = launch;
            id = null;
            lastEvent = DateTimeOffset.MinValue;
            lastEventIsRoute = false;
            readers.Clear();
        }
        var paths = new HashSet<string>(files.Where(file => LaunchId(file) == launch)
            .OrderByDescending(file => file.LastWriteTimeUtc).Take(16).Select(file => file.FullName), StringComparer.OrdinalIgnoreCase);
        foreach (var path in readers.Keys.Where(path => !paths.Contains(path)).ToArray()) readers.Remove(path);
        foreach (var path in paths)
            if (!readers.ContainsKey(path)) readers.Add(path, new FileTail(path));
    }

    private static string LaunchId(FileInfo file)
    {
        var name = file.Name;
        Guid launch;
        return name.Length > LogPrefix.Length + 36 && Guid.TryParseExact(name.Substring(LogPrefix.Length, 36), "D", out launch)
            ? launch.ToString("D") : null;
    }

    private void Apply(string line)
    {
        string nextId;
        DateTimeOffset at;
        bool isRoute;
        if (!TryParse(line, out at, out nextId, out isRoute)) return;
        if (at < lastEvent || (at == lastEvent && lastEventIsRoute && !isRoute)) return;
        lastEvent = at;
        lastEventIsRoute = isRoute;
        id = nextId;
    }

    internal static bool TryParse(string line, out DateTimeOffset at, out string threadId, out bool isRoute)
    {
        at = DateTimeOffset.MinValue;
        threadId = null;
        isRoute = line.IndexOf(RouteMarker, StringComparison.Ordinal) >= 0;
        var activity = line.IndexOf(ActivityMarker, StringComparison.Ordinal);
        if (!isRoute && activity < 0) return false;
        int timeEnd = line.IndexOf(' ');
        if (timeEnd < 0 || !DateTimeOffset.TryParse(line.Substring(0, timeEnd), CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) return false;

        Guid id;
        if (isRoute)
        {
            var route = OwnerRoute.Match(line).Groups["value"].Value.TrimEnd('/');
            if (route.StartsWith("/local/", StringComparison.Ordinal) && Guid.TryParseExact(route.Substring(7), "D", out id))
            {
                threadId = id.ToString("D");
                return true;
            }
            // A known landing route clears the selected chat. Owner loss and a window blur do not.
            return route == "/local";
        }

        var fields = line.Substring(activity + ActivityMarker.Length);
        if (!Active.IsMatch(fields) || Hidden.IsMatch(fields) || !Guid.TryParseExact(Conversation.Match(fields).Groups["value"].Value, "D", out id)) return false;
        threadId = id.ToString("D");
        return true;
    }

    private static IEnumerable<string> LogRoots()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local)) return new string[0];
        var roots = new List<string> { Path.Combine(local, "Codex", "Logs") };
        try
        {
            foreach (string package in Directory.GetDirectories(Path.Combine(local, "Packages"), "OpenAI.Codex_*"))
                roots.Add(Path.Combine(package, "LocalCache", "Local", "Codex", "Logs"));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return roots;
    }
}
