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

        var custom = Option(args, "--data");
        var folder = Path.GetFullPath(custom ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TIP"));

        // One copy per data folder. A second start shows the first window; --quit closes it (used by the installer).
        var id = "TIP-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(folder.ToUpperInvariant())))[..16];
        if (args.Contains("--quit")) return Quit(id);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, id, out var first);
        if (!first) { show.Set(); return 0; }
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-quit");

        App.App.StartHidden = args.Contains("--tray");
        App.App.CreateSession = () => new TipSession(folder, new PlatformServices(new NeighborResolver(), new AlertSound(), new Autostart(),
            new TerminalLauncher(), new RemoteAccess(), new NmapLocator(), new PrivilegeChecker(), new MotionPreference()));
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => Dispatcher.UIThread.Post(() => (Application.Current as App.App)?.ShowMain()), null, Timeout.Infinite, false);
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => Dispatcher.UIThread.Post(() => (Application.Current as App.App)?.Exit()), null, Timeout.Infinite, true);

        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime([]); }
        catch (Exception e)
        {
            try { Directory.CreateDirectory(folder); File.AppendAllText(Path.Combine(folder, "error.log"), $"{DateTime.Now:O} {e}{Environment.NewLine}"); } catch (IOException) { }
            NativeMessage.Show(e is NewerDataException ? "TIP data was created by a newer version. Install the newest TIP.\nMəlumat TIP-in daha yeni versiyasındandır. Ən yeni TIP-i quraşdırın."
                : $"TIP could not start. Details: {Path.Combine(folder, "error.log")}\nTIP başlamadı. Təfərrüatlar bu fayldadır.");
            return 1;
        }
    }

    /// <summary>Asks a running copy to close and waits up to 10 seconds.</summary>
    private static int Quit(string id)
    {
        for (var i = 0; i < 100; i++)
        {
            if (!EventWaitHandle.TryOpenExisting(id + "-quit", out var quit)) return 0;
            using (quit) quit.Set();
            Thread.Sleep(100);
        }
        return 1;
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
