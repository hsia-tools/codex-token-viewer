using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;

internal sealed class StartupRegistration
{
    private const string ShortcutName = "Codex Token Viewer.lnk";
    private const string Description = "Follow Codex desktop startup and shutdown";
    private const string LegacyDescription = "Show the Codex Token Viewer bar when Codex is in the foreground";
    private readonly string startupDirectory;
    private readonly string stateDirectory;
    private readonly string executable;

    public StartupRegistration() : this(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.DoNotVerify),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexTokenViewer"),
        Assembly.GetExecutingAssembly().Location) { }

    internal StartupRegistration(string startupDirectory, string stateDirectory, string executable)
    {
        this.startupDirectory = startupDirectory;
        this.stateDirectory = stateDirectory;
        this.executable = executable;
    }

    private string Marker { get { return Path.Combine(stateDirectory, "startup-initialized"); } }
    private string Shortcut { get { return Path.Combine(startupDirectory, ShortcutName); } }

    public void Initialize()
    {
        TryUpdate(delegate {
            string target = ManagedTarget();
            // A missing shortcut after initialization means the user has turned startup off.
            if (target == null && File.Exists(Marker)) return;
            Register(target);
            RememberInitialization();
        });
    }

    public bool IsEnabled()
    {
        bool enabled = false;
        TryUpdate(delegate { enabled = ManagedTarget() != null; });
        return enabled;
    }

    public bool SetEnabled(bool enabled)
    {
        return TryUpdate(delegate {
            string target = ManagedTarget();
            if (enabled) Register(target);
            RememberInitialization();
            if (!enabled && target != null) File.Delete(Shortcut);
        });
    }

    private string ManagedTarget()
    {
        if (string.IsNullOrWhiteSpace(startupDirectory)) throw new IOException("Windows Startup folder is unavailable.");
        if (!File.Exists(Shortcut)) return null;
        return UseShortcut<string>(Shortcut, link => {
            string target = link.TargetPath;
            string description = link.Description;
            if ((description == Description || description == LegacyDescription) &&
                (SameExecutable(target) || string.Equals(Path.GetFileName(target), "CodexTokenViewer.exe", StringComparison.OrdinalIgnoreCase)))
                return target;
            throw new IOException("The Startup shortcut belongs to another application.");
        });
    }

    private void Register(string previousTarget)
    {
        if (SameExecutable(previousTarget)) return;
        // Save the full shortcut before replacing an existing registration.
        string staging = Path.Combine(startupDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string stagedShortcut = Path.Combine(staging, ShortcutName);
        try
        {
            UseShortcut(stagedShortcut, link => {
                link.TargetPath = executable;
                link.WorkingDirectory = Path.GetDirectoryName(executable);
                link.Description = Description;
                link.Save();
                return true;
            });
            if (previousTarget == null) File.Move(stagedShortcut, Shortcut);
            else File.Replace(stagedShortcut, Shortcut, null);
        }
        finally
        {
            File.Delete(stagedShortcut);
            Directory.Delete(staging);
        }
    }

    private bool SameExecutable(string path)
    {
        return string.Equals(path, executable, StringComparison.OrdinalIgnoreCase);
    }

    private void RememberInitialization()
    {
        if (File.Exists(Marker)) return;
        Directory.CreateDirectory(stateDirectory);
        File.WriteAllText(Marker, string.Empty);
    }

    private static T UseShortcut<T>(string path, Func<dynamic, T> use)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
        object shell = Activator.CreateInstance(shellType);
        try
        {
            object link = ((dynamic)shell).CreateShortcut(path);
            try { return use(link); }
            finally { Marshal.ReleaseComObject(link); }
        }
        finally { Marshal.ReleaseComObject(shell); }
    }

    private static bool TryUpdate(Action update)
    {
        try { update(); return true; }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (COMException) { }
        catch (SecurityException) { }
        return false;
    }
}
