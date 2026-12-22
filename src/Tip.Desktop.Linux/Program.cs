using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Mac;
using Tip.Platform.Linux;

namespace Tip.Desktop.Linux;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (Option(args, "--update-vendors") is { } target) return UpdateVendors(target);
        if (args.Contains("--quit")) return SingleInstance.QuitAll();

        var custom = Option(args, "--data");
        var folder = Path.GetFullPath(custom ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TIP"));

        // One copy per data folder. A second start shows the first window.
        using var instance = SingleInstance.TryStart(folder);
        if (instance is null) return SingleInstance.ShowOther(folder) ? 0 : 1;

        App.App.StartHidden = args.Contains("--tray");
        App.App.TrayAvailable = Tray.IsAvailable();
        App.App.CreateSession = () => new TipSession(folder, new PlatformServices(new NeighborResolver(), new AlertSound(), new Autostart(),
            new TerminalLauncher(), new RemoteAccess(), new NmapLocator(), new PrivilegeChecker(), new MotionPreference(), new WinBox()));
        // Not earlier: a message before Avalonia has started would give its dispatcher to the wrong thread. Early messages are kept.
        App.App.Started = app => instance.Listen(
            () => Dispatcher.UIThread.Post(app.ShowMain),
            () => Dispatcher.UIThread.Post(app.Exit));

        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime([]); }
        catch (Exception e)
        {
            try { Directory.CreateDirectory(folder); File.AppendAllText(Path.Combine(folder, "error.log"), $"{DateTime.Now:O} {e}{Environment.NewLine}"); } catch (IOException) { }
            ErrorMessage.Show(e is NewerDataException ? "TIP data was created by a newer version. Install the newest TIP.\nMəlumat TIP-in daha yeni versiyasındandır. Ən yeni TIP-i quraşdırın."
                : $"TIP could not start. Details: {Path.Combine(folder, "error.log")}\nTIP başlamadı. Təfərrüatlar bu fayldadır.");
            return 1;
        }
    }

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>Exit code 0 means that the file was written.</summary>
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

    /// <summary>
    /// Inter, which is inside the program, is also the default font. Avalonia asks fontconfig for one otherwise and stops when
    /// a system has no fonts, as minimal installations do. The window looks the same: AppFont falls back to Inter on Linux.
    /// </summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>().UsePlatformDetect().WithInterFont()
        .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" });
}

/// <summary>A message when the window cannot open: on standard error, and as a desktop notification when one can be sent.</summary>
internal static class ErrorMessage
{
    public static void Show(string text)
    {
        Console.Error.WriteLine(text);
        try
        {
            if (Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") is null) return;
            var notify = new[] { "/usr/bin/notify-send", "/bin/notify-send" }.FirstOrDefault(File.Exists);
            if (notify is null) return;
            var info = new System.Diagnostics.ProcessStartInfo(notify) { UseShellExecute = false };
            foreach (var a in new[] { "--urgency=critical", "--app-name=TIP", "TIP", text }) info.ArgumentList.Add(a);
            info.Environment.Remove("LD_LIBRARY_PATH");
            using var p = System.Diagnostics.Process.Start(info);
            p?.WaitForExit(3000);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }
}
