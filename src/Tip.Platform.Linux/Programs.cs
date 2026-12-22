using System.Diagnostics;

namespace Tip.Platform.Linux;

/// <summary>Finds and starts the programs of the user's system. Distributions differ in which ones they have.</summary>
internal static class Programs
{
    /// <summary>Full path of the first program in PATH with this name, or null.</summary>
    public static string? Find(string name)
    {
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "/usr/local/bin:/usr/bin:/bin").Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Path.IsPathFullyQualified(folder)) continue;
            var path = Path.Combine(folder, name);
            if (IsExecutable(path)) return path;
        }
        return null;
    }

    public static string? FindFirst(params string[] names) => names.Select(Find).FirstOrDefault(p => p is not null);

    public static bool IsExecutable(string path)
    {
        try
        {
            return File.Exists(path) && (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Starts a program without a shell. The arguments are passed one by one, never as one command line.</summary>
    public static void Start(string path, IEnumerable<string> arguments)
    {
        var info = new ProcessStartInfo(path) { UseShellExecute = false };
        foreach (var a in arguments) info.ArgumentList.Add(a);
        // An AppImage may set these for itself; programs of the system must not load its libraries.
        info.Environment.Remove("LD_LIBRARY_PATH");
        info.Environment.Remove("LD_PRELOAD");
        Process.Start(info)?.Dispose();
    }

    /// <summary>Runs a program and returns its output, or null when it is missing, fails or takes longer than the timeout.</summary>
    public static string? Output(string name, TimeSpan timeout, params string[] arguments)
    {
        if (Find(name) is not { } path) return null;
        try
        {
            var info = new ProcessStartInfo(path) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in arguments) info.ArgumentList.Add(a);
            info.Environment.Remove("LD_LIBRARY_PATH");
            using var process = Process.Start(info);
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(timeout)) { process.Kill(); return null; }
            return process.ExitCode == 0 ? output.Result : null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return null; }
    }
}
