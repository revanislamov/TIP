using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Tip.App.Services;
using Tip.App.Views;
using Tip.Core.Data;
using Tip.Core.MikroTik;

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
    [AvaloniaFact] public Task Light_en() => Draw("light-en", false, 1, 1180, 720);
    [AvaloniaFact] public Task Dark_en() => Draw("dark-en", true, 1, 1180, 720);
    [AvaloniaFact] public Task Dark_en_150() => Draw("dark-en-150", true, 1.5, 880, 540);

    private static async Task Draw(string name, bool dark, double scale, double width, double height)
    {
        var english = name.Contains("-en");
        await using var h = new TestHost(english ? TestHost.SampleEn : TestHost.Sample);
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (english) h.Main.Settings.LanguageIndex = 1;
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
        h.Main.Devices.Layout.Index = 1;
        h.Main.Devices.Rows[1].IsChecked = h.Main.Devices.Rows[3].IsChecked = true;
        Shoot(w, name + "-devices-tiles");
        h.Main.Devices.Layout.Index = 3;
        Shoot(w, name + "-devices-tiles-3");
        h.Main.Devices.Layout.Index = 0;
        Shoot(w, name + "-devices-checked");
        h.Main.Devices.Checks.All = false;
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
        h.Main.Scan.Nmap.Hosts.Add(new(new("192.0.2.10", "", "printer.example", "Linux 5.X", [new(80, "tcp", "http", "nginx 1.26", "open", [new("http-title", "Example page")]), new(631, "tcp", "ipp", ""), new(161, "udp", "snmp", "", "open|filtered")], "Example", null, ["1. 192.0.2.1", "2. 192.0.2.10"])));
        h.Main.Scan.Nmap.HasRun = true;
        Shoot(w, name + "-nmap");
        h.Main.Scan.Nmap.ShowOptions = true;
        Shoot(w, name + "-nmap-options");
        h.Main.Scan.Nmap.ShowOptions = false;
        h.Main.Scan.Mode = 2;
        Shoot(w, name + "-router-empty");
        h.Main.Scan.Router.Show(Router);
        Shoot(w, name + "-router-devices");
        h.Main.Scan.Router.Section = 1;
        Shoot(w, name + "-router-vlans");
        h.Main.Scan.Router.Section = 2;
        Shoot(w, name + "-router-ports");
        h.Main.PageIndex = 2;
        h.Main.Cable.Selected = h.Main.Devices.Rows[3];
        h.Main.Cable.EditNoteCommand.Execute(null);
        Shoot(w, name + "-note");
        h.Main.Dialog!.Cancel();
        h.Main.Cable.Selected = null;
        h.Main.Devices.SetIgnored([h.Main.Devices.Rows[3], h.Main.Devices.Rows[6]], true); // one online, one offline
        Shoot(w, name + "-cable");
        h.Main.PageIndex = 4;
        h.Main.Tick();
        Shoot(w, name + "-history");
        h.Main.PageIndex = 5;
        Shoot(w, name + "-settings");
        w.Close();
        alerts.Hide();
    }

    private static readonly RouterSnapshot Router = new("Office", "hEX S", "7.16.1", "5d",
        [new("192.0.2.10", "00:11:22:00:00:0A", "Printer", "ether3", "10", ""), new("192.0.2.20", "00:11:22:00:00:14", "cam-entrance", "ether5", "20", ""), new("192.0.2.40", "00:11:22:00:00:28", "AP-hall", "ether2", "", "MikroTik cAP ax")],
        [new("10", "office", "bridge", "bridge (T), ether3, ether4", "192.0.2.1/24", "192.0.2.0/24"), new("20", "cameras", "bridge", "bridge (T), ether5", "", "")],
        [new("ether1", "ether", true, false, "00:11:22:00:01:01", "WAN", 0), new("ether2", "ether", true, false, "00:11:22:00:01:02", "", 1), new("ether4", "ether", false, false, "00:11:22:00:01:04", "", 0)]);

    /// <summary>The topology, its forms and the languages that the other pictures do not show.</summary>
    [AvaloniaTheory]
    [InlineData("map-light-az", false, "az", 1, 1180, 720)]
    [InlineData("map-light-en", false, "en", 1, 1180, 720)]
    [InlineData("map-light-tr", false, "tr", 1, 1180, 720)]
    [InlineData("map-dark-ru", true, "ru", 1, 1180, 720)]
    [InlineData("map-light-ru-125", false, "ru", 1.25, 1000, 600)]
    [InlineData("map-dark-tr-150", true, "tr", 1.5, 880, 540)]
    public async Task Topology(string name, bool dark, string language, double scale, double width, double height)
    {
        await using var h = new TestHost([
            new() { Ip = "192.0.2.1", Name = "Router", Kind = DeviceKind.Router }, new() { Ip = "192.0.2.2", Name = "Core switch", Kind = DeviceKind.Switch },
            new() { Ip = "192.0.2.3", Name = "AP reception", Kind = DeviceKind.AccessPoint }, new() { Ip = "192.0.2.40", Name = "NVR", Kind = DeviceKind.Recorder, Model = "DS-7608NI-K2" },
            new() { Ip = "192.0.2.41", Name = "Entrance", Kind = DeviceKind.FaceTerminal, Model = "Hikvision DS-K1T341CMF" },
            .. Enumerable.Range(50, 14).Select(i => new Device { Ip = $"192.0.2.{i}", Name = $"Camera {i - 49}", Kind = DeviceKind.Camera }), .. (language == "en" ? TestHost.SampleEn : TestHost.Sample)[2..4]]);
        h.Main.Settings.LanguageIndex = Array.IndexOf(L.Languages, language);
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var w = h.Show(width, height);
        w.SetRenderScaling(scale);
        long Id(int last) => h.Main.Devices.Rows.Single(r => r.Ip == $"192.0.2.{last}").Id;
        var hub = h.Session.AddHub("PoE switch");
        var map = h.Main.Map;
        map.Refresh();
        map.Attach([Id(2)], Id(1), "1");
        map.Attach([hub.Id], Id(2), "24");
        map.Attach([Id(3), Id(40), Id(41)], Id(2), null);
        map.Attach([.. Enumerable.Range(50, 14).Select(Id)], hub.Id, null);
        map.Attach([Id(50)], hub.Id, "3");
        foreach (var i in new[] { 52, 41 }) h.Network.Down[$"192.0.2.{i}"] = true;
        h.Session.Monitor.Start();
        await h.Until(() => h.Main.Devices.OfflineCount == 2 && h.Main.Devices.OnlineCount == h.Main.Devices.Rows.Count - 2);
        h.Main.PageIndex = 3;
        h.Main.Tick();
        map.SelectMany([Id(41)]);
        Shoot(w, name);
        map.EditCommand.Execute(null);
        Shoot(w, name + "-dialog");
        h.Main.Dialog!.Cancel();
        map.SelectMany([Id(50), Id(51)]);
        map.LinkCommand.Execute(null);
        Shoot(w, name + "-link");
        h.Main.Dialog!.Cancel();
        h.Main.PageIndex = 0;
        h.Main.Devices.Selected = h.Main.Devices.Rows[4];
        Shoot(w, name + "-devices");
        h.Main.Devices.Selected = null;
        foreach (var group in new[] { "A", "B" }) h.Main.Devices.Rows[group == "A" ? 0 : 1].Save(h.Main.Devices.Rows[group == "A" ? 0 : 1].Device with { Group = group });
        h.Main.Devices.ManageGroupsCommand.Execute(null);
        Shoot(w, name + "-groups");
        h.Main.Dialog!.Cancel();
        h.Main.PageIndex = 2;
        Shoot(w, name + "-cable");
        h.Main.PageIndex = 5;
        Shoot(w, name + "-settings");
        w.Close();
    }

    /// <summary>The wall with many devices, as it is used during cable work.</summary>
    [AvaloniaFact]
    public async Task Many_tiles()
    {
        await using var h = new TestHost([.. Enumerable.Range(1, 60).Select(i => new Tip.Core.Data.Device { Ip = $"192.0.2.{i}", Name = i % 3 == 0 ? "" : $"AP {i}" })]);
        var w = h.Show();
        foreach (var i in new[] { 4, 5, 6 }) h.Network.Down[$"192.0.2.{i}"] = true;
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 57 && h.Main.Devices.OfflineCount == 3);
        h.Main.PageIndex = 2;
        h.Main.Devices.SetIgnored(h.Main.Devices.Rows.Take(5), true);
        Shoot(w, "many-cable");
        h.Main.PageIndex = 0;
        h.Main.Devices.Layout.Index = 1;
        Shoot(w, "many-devices");
        w.Close();
    }

    /// <summary>Settings before the vendor database is downloaded, as a new user sees them.</summary>
    [AvaloniaFact]
    public async Task Settings_without_vendors()
    {
        await using var h = new TestHost(TestHost.SampleEn);
        h.Main.Settings.LanguageIndex = 1;
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        var w = h.Show(1180, 720);
        h.Main.PageIndex = 5;
        h.Main.Settings.VendorText = L.T("Set.VendorsNone");
        Shoot(w, "settings-no-vendors");
        w.Close();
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
        Shoot(w, "empty-map");
        h.Main.PageIndex = 4;
        Shoot(w, "empty-history");
        w.Close();
    }
}
