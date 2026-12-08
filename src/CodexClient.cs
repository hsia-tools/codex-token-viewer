using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Json = System.Collections.Generic.Dictionary<string, object>;

internal static class Data
{
    public static Json Parse(string line)
    {
        return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.DeserializeObject(line) as Json;
    }

    public static Json TryParse(string line)
    {
        try { return Parse(line.TrimStart('\ufeff')); }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    public static string Encode(object value) { return new JavaScriptSerializer().Serialize(value); }

    public static object Get(this Json fields, string key)
    {
        object value;
        return fields != null && fields.TryGetValue(key, out value) ? value : null;
    }

    public static Json Object(this Json fields, string key) { return fields.Get(key) as Json; }
    public static string Text(this Json fields, string key) { return fields.Get(key) as string; }
    public static long? Integer(this Json fields, string key)
    {
        object value = fields.Get(key);
        return value is int || value is long ? (long?)Convert.ToInt64(value) : null;
    }

    public static double? Number(this Json fields, string key)
    {
        object value = fields.Get(key);
        return value is int || value is long || value is double || value is decimal
            ? (double?)Convert.ToDouble(value) : null;
    }

    public static DateTimeOffset? Unix(long? value)
    {
        if (!value.HasValue) return null;
        try { return DateTimeOffset.FromUnixTimeSeconds(value.Value); }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}

internal sealed class CodexClient : IDisposable
{
    private readonly Process process;
    private readonly object gate = new object();
    private readonly Dictionary<int, TaskCompletionSource<Json>> pending = new Dictionary<int, TaskCompletionSource<Json>>();
    private int nextId;
    private bool closed;

    public bool Closed { get { lock (gate) return closed; } }

    public CodexClient(string executable)
    {
        process = new Process { StartInfo = new ProcessStartInfo(executable, "app-server --listen stdio://") {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        } };
        process.ErrorDataReceived += delegate { }; // Drain diagnostic output without storing it.
        try
        {
            process.Start();
            process.BeginErrorReadLine();
            Task.Run((Func<Task>)ReadAsync);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public async Task InitializeAsync()
    {
        var version = typeof(CodexClient).Assembly.GetName().Version.ToString(3);
        await RequestAsync("initialize", new { clientInfo = new { name = "codex-token-viewer", version = version } }).ConfigureAwait(false);
        lock (gate) Write(new { method = "initialized" });
    }

    public async Task<Json> RequestAsync(string method, object parameters = null)
    {
        var reply = new TaskCompletionSource<Json>(TaskCreationOptions.RunContinuationsAsynchronously);
        int id;
        lock (gate)
        {
            if (closed) throw new IOException("Codex App Server 已断开");
            id = ++nextId;
            pending.Add(id, reply);
            try { Write(new { id = id, method = method, @params = parameters }); }
            catch { pending.Remove(id); throw; }
        }
        try
        {
            if (await Task.WhenAny(reply.Task, Task.Delay(TimeSpan.FromSeconds(9))).ConfigureAwait(false) != reply.Task)
                throw new TimeoutException("Codex App Server 请求超时");
            return await reply.Task.ConfigureAwait(false);
        }
        finally { lock (gate) pending.Remove(id); }
    }

    private void Write(object message)
    {
        process.StandardInput.WriteLine(Data.Encode(message));
        process.StandardInput.Flush();
    }

    private async Task ReadAsync()
    {
        try
        {
            string line;
            while ((line = await process.StandardOutput.ReadLineAsync().ConfigureAwait(false)) != null)
            {
                Json response;
                try { response = Data.Parse(line); }
                catch (ArgumentException) { continue; }
                var id = response.Integer("id");
                if (!id.HasValue) continue;
                TaskCompletionSource<Json> reply;
                lock (gate) pending.TryGetValue((int)id.Value, out reply);
                if (reply == null) continue;
                var error = response.Object("error");
                if (error != null)
                    reply.TrySetException(new IOException("Codex 接口返回错误 " + error.Integer("code")));
                else
                    reply.TrySetResult(response.Object("result"));
            }
        }
        catch (IOException) { }
        catch (InvalidOperationException) { }
        finally { ClosePending(); }
    }

    private void ClosePending()
    {
        lock (gate)
        {
            closed = true;
            foreach (var reply in pending.Values) reply.TrySetException(new IOException("Codex App Server 已断开"));
            pending.Clear();
        }
    }

    public void Dispose()
    {
        ClosePending();
        try { if (!process.HasExited) process.Kill(); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        process.Dispose();
    }

    public static string FindExecutable(string explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            if (File.Exists(explicitPath)) return Path.GetFullPath(explicitPath);
            throw new FileNotFoundException("找不到指定的 Codex CLI");
        }
        foreach (var running in Process.GetProcessesByName("Codex"))
        {
            using (running)
            {
                try
                {
                    var parent = Path.GetDirectoryName(running.MainModule.FileName);
                    var cli = Path.Combine(parent, "resources", "codex.exe");
                    if (File.Exists(cli)) return cli;
                    if (string.Equals(Path.GetFileName(parent), "resources", StringComparison.OrdinalIgnoreCase))
                        return running.MainModule.FileName;
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
        }
        var directories = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
        foreach (var directory in directories.Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            var cli = Path.Combine(directory.Trim('"'), "codex.exe");
            if (File.Exists(cli)) return cli;
        }
        throw new FileNotFoundException("找不到 Codex CLI。请打开 Codex 桌面端，或用 --codex 指定 codex.exe");
    }
}
