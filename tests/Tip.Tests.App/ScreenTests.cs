using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Tip.App.Views;

namespace Tip.Tests.App;

/// <summary>Draws every screen. Set TIP_SHOTS to a folder to keep the pictures.</summary>
public class ScreenTests
{
    private static readonly string? Shots = Environment.GetEnvironmentVariable("TIP_SHOTS");

    private static void Shoot(Window w, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var frame = w.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Shots is null) return;
        Directory.CreateDirectory(Shots);
        frame.Save(Path.Combine(Shots, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }

    [AvaloniaFact] public Task Light() => Draw("light", false, 1, 1180, 720);
    [AvaloniaFact] public Task Dark() => Draw("dark", true, 1, 1180, 720);
    [AvaloniaFact] public Task Light_en_125() => Draw("light-en-125", false, 1.25, 1000, 600);
    [AvaloniaFact] public Task Dark_en_150() => Draw("dark-en-150", true, 1.5, 880, 540);

    private static async Task Draw(string name, bool dark, double scale, double width, double height)
    {
        await using var h = new TestHost(TestHost.Sample);
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (name.Contains("en")) h.Main.Settings.LanguageIndex = 1;
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var w = h.Show(width, height);
        w.SetRenderScaling(scale);
        h.Network.Down["192.0.2.30"] = true;
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 6 && h.Main.Devices.OfflineCount == 1);
        h.Network.Down["192.0.2.11"] = true;
        await h.Until(() => h.Main.Cable.Open.Count == 1);
        var alerts = new AlertWindow(h.Main.Cable, false);
        alerts.Show();
        Shoot(alerts, name + "-card-red");
        foreach (var ip in new[] { "192.0.2.20", "192.0.2.21", "192.0.2.10" }) h.Network.Down[ip] = true;
        await h.Until(() => h.Main.Cable.Open.Count == 2 && h.Main.Cable.Open[0].Members.Count == 3);
        h.Network.Down.TryRemove("192.0.2.11", out _);
        await h.Until(() => h.Main.Cable.Open[1].IsResolved);
        Shoot(alerts, name + "-card-switch");
        alerts.Hide();

        Shoot(w, name + "-devices");
        h.Main.Devices.Selected = h.Main.Devices.Rows[2];
        Shoot(w, name + "-devices-panel");
        h.Main.Devices.EditCommand.Execute(null);
        Shoot(w, name + "-dialog");
        h.Main.Dialog!.Cancel();
        h.Main.PageIndex = 1;
        Shoot(w, name + "-scan-empty");
        h.Main.Scan.Range = "1-40";
        h.Main.Scan.StartCommand.Execute(null);
        await h.Until(() => h.Main.Scan.HasRun, 15);
        Shoot(w, name + "-scan");
        h.Main.Scan.Mode = 1;
        Shoot(w, name + "-nmap-missing");
        h.Main.Scan.Nmap.IsInstalled = true;
        h.Main.Scan.Nmap.Hosts.Add(new(new("192.0.2.10", "", "printer.example", "Linux 5.X", [new(80, "tcp", "http", "nginx 1.26"), new(631, "tcp", "ipp", "")])));
        h.Main.Scan.Nmap.HasRun = true;
        Shoot(w, name + "-nmap");
        h.Main.PageIndex = 2;
        Shoot(w, name + "-cable");
        h.Main.PageIndex = 3;
        h.Main.Tick();
        Shoot(w, name + "-history");
        h.Main.PageIndex = 4;
        Shoot(w, name + "-settings");
        w.Close();
        alerts.Hide();
    }

    [AvaloniaFact]
    public async Task Empty_app()
    {
        await using var h = new TestHost();
        var w = h.Show();
        Shoot(w, "empty-devices");
        h.Main.PageIndex = 2;
        Shoot(w, "empty-cable");
        h.Main.PageIndex = 3;
        Shoot(w, "empty-history");
        w.Close();
    }
}
