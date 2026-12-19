using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Avalonia;
using Avalonia.Threading;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Mac;
using Tip.Platform.Windows;

namespace Tip.Desktop.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (Option(args, "--update-vendors") is { } target) return UpdateVendors(target);
        if (args.Contains("--quit")) return QuitAll();

        var custom = Option(args, "--data");
        var folder = Path.GetFullPath(custom ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TIP"));

        // One copy per data folder. A second start shows the first window.
        var id = "TIP-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(folder.ToUpperInvariant())))[..16];
        using var show = CreateEvent(id, out var first);
        if (!first) { show.Set(); return 0; }
        using var quit = CreateEvent(QuitName(Environment.ProcessId), out _);

        App.App.StartHidden = args.Contains("--tray");
        App.App.CreateSession = () => new TipSession(folder, new PlatformServices(new NeighborResolver(), new AlertSound(), new Autostart(),
            new TerminalLauncher(), new RemoteAccess(), new NmapLocator(), new PrivilegeChecker(), new MotionPreference(), new Speech(), new WinBox()));
        // Not earlier: a signal before Avalonia has started would give its dispatcher to the wrong thread. Early signals are kept.
        App.App.Started = app =>
        {
            ThreadPool.RegisterWaitForSingleObject(show, (_, _) => Dispatcher.UIThread.Post(app.ShowMain), null, Timeout.Infinite, false);
            ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => Dispatcher.UIThread.Post(app.Exit), null, Timeout.Infinite, true);
        };

        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime([]); }
        catch (Exception e)
        {
            try { Directory.CreateDirectory(folder); File.AppendAllText(Path.Combine(folder, "error.log"), $"{DateTime.Now:O} {e}{Environment.NewLine}"); } catch (IOException) { }
            NativeMessage.Show(e is NewerDataException ? "TIP data was created by a newer version. Install the newest TIP.\nMəlumat TIP-in daha yeni versiyasındandır. Ən yeni TIP-i quraşdırın."
                : $"TIP could not start. Details: {Path.Combine(folder, "error.log")}\nTIP başlamadı. Təfərrüatlar bu fayldadır.");
            return 1;
        }
    }

    private static string QuitName(int processId) => $@"Global\TIP-quit-{processId}";

    /// <summary>
    /// An event that the same user can signal with and without administrator rights, and that an installer
    /// started with another administrator account can signal too.
    /// </summary>
    private static EventWaitHandle CreateEvent(string name, out bool created)
    {
        var security = new EventWaitHandleSecurity();
        using var user = WindowsIdentity.GetCurrent();
        foreach (var sid in new[] { user.User!, new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) })
            security.AddAccessRule(new EventWaitHandleAccessRule(sid, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, name, out created, security);
    }

    /// <summary>Closes every running copy of this program file. Exit code 1 means that one is still running after 10 seconds.</summary>
    private static int QuitAll()
    {
        var copies = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath)).Where(IsOtherCopy).ToList();
        var clock = Stopwatch.StartNew();
        while (true)
        {
            copies.RemoveAll(p => p.HasExited);
            if (copies.Count == 0) return 0;
            if (clock.Elapsed > TimeSpan.FromSeconds(10)) return 1;
            foreach (var p in copies) // repeated, because a copy that is still starting has no event yet
                try { if (EventWaitHandle.TryOpenExisting(QuitName(p.Id), out var quit)) using (quit) quit.Set(); }
                catch (UnauthorizedAccessException) { } // runs with more rights than this process
            Thread.Sleep(100);
        }
    }

    private static bool IsOtherCopy(Process p)
    {
        if (p.Id == Environment.ProcessId) return false;
        try { return string.Equals(p.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { return false; } // not accessible or already closed
    }

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>Used by the installer. Exit code 0 means that the file was written.</summary>
    private static int UpdateVendors(string target)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            VendorFile.DownloadAsync(http, target, null, CancellationToken.None).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException) { return 1; }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>().UsePlatformDetect().WithInterFont();
}

internal static partial class NativeMessage
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);

    public static void Show(string text) => MessageBox(0, text, "TIP", 0x10);
}
