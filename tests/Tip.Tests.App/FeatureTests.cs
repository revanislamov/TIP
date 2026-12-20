using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Tip.App.Controls;
using Tip.App.Services;
using Tip.App.ViewModels;
using Tip.App.Views;
using Tip.Core.Data;
using Tip.Core.MikroTik;
using Tip.Core.Monitoring;
using Tip.Core.Net;
using Tip.Core.Nmap;

namespace Tip.Tests.App;

/// <summary>Bulk selection, tiles, speech, network choice, nmap options, MikroTik and copying.</summary>
public class FeatureTests
{
    [AvaloniaFact]
    public async Task Checked_devices_are_copied_grouped_and_deleted()
    {
        await using var h = new TestHost(TestHost.Sample);
        h.Session.Monitor.Start();
        var d = h.Main.Devices;
        await h.Until(() => d.Rows.All(r => r.Mac.Length > 0));
        Assert.Equal(false, d.Checks.All);
        d.Rows[0].IsChecked = d.Rows[1].IsChecked = true;
        Assert.Equal((2, (bool?)null), (d.Checks.Count, d.Checks.All));
        await d.CopyCommand.ExecuteAsync(null);
        Assert.Equal(["192.0.2.1", "192.0.2.2"], h.Ui.Copied.Split(Environment.NewLine));
        await d.CopyMacCommand.ExecuteAsync(null);
        Assert.Equal(["00:11:22:00:00:01", "00:11:22:00:00:02"], h.Ui.Copied.Split(Environment.NewLine));
        await d.CopyRowsCommand.ExecuteAsync(null);
        Assert.StartsWith("192.0.2.1\tRouter\t00:11:22:00:00:01\t", h.Ui.Copied);

        d.SetGroupCommand.Execute(null);
        ((GroupDialog)h.Main.Dialog!).Group = "Yeni qrup";
        h.Main.Dialog.OkCommand.Execute(null);
        Assert.Equal(2, h.Session.Db.GetDevices().Count(x => x.Group == "Yeni qrup"));

        d.Checks.All = false;
        d.Search = "kamera";
        d.Checks.All = true; // only the two rows that are shown
        Assert.Equal(2, d.Checks.Count);
        d.DeleteCommand.Execute(null);
        h.Main.Dialog!.OkCommand.Execute(null);
        d.Search = "";
        Assert.Equal(5, h.Session.Db.GetDevices().Count);
        Assert.Equal(0, d.Checks.Count);
    }

    [AvaloniaFact]
    public async Task Hidden_row_is_not_deleted_with_the_checked_ones()
    {
        await using var h = new TestHost(TestHost.Sample);
        var d = h.Main.Devices;
        d.Checks.All = true;
        d.Search = "kassa";
        d.DeleteCommand.Execute(null);
        h.Main.Dialog!.OkCommand.Execute(null);
        Assert.Equal(6, h.Session.Db.GetDevices().Count);
    }

    [AvaloniaFact]
    public async Task Layout_is_remembered_and_the_wall_shows_all_devices()
    {
        await using var h = new TestHost([.. Enumerable.Range(1, 40).Select(i => new Device { Ip = $"192.0.2.{i}" })]);
        h.Main.Devices.Layout.Index = 1;
        var w = h.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var wall = w.GetVisualDescendants().OfType<DeviceWall>().First(x => x.IsEffectivelyVisible);
        var scroll = wall.GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.Equal(40, wall.GetVisualDescendants().OfType<ListBoxItem>().Count());
        Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{scroll.Extent} {scroll.Viewport}");
        w.Close();
        Assert.Equal(1, new LayoutChoice(h.Session.Db, "devices", 0).Index);
        Assert.Equal(0, new LayoutChoice(h.Session.Db, "scan", 0).Index);
    }

    [Theory]
    [InlineData(1, 1000, 600, 1)]
    [InlineData(9, 1000, 600, 3)]
    [InlineData(16, 1000, 600, 4)]
    [InlineData(2, 1200, 600, 2)]
    [InlineData(2, 300, 600, 1)]
    public void Best_number_of_columns(int count, double width, double height, int columns) => Assert.Equal(columns, FitPanel.BestColumns(count, width, height));

    private static async Task<TestHost> CableAsync()
    {
        var h = new TestHost(TestHost.Sample);
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 7);
        return h;
    }

    [AvaloniaFact]
    public async Task One_device_gives_an_azerbaijani_sentence()
    {
        await using var h = await CableAsync();
        h.Network.Down["192.0.2.11"] = true;
        await h.Until(() => h.Platform.Played.Count == 1);
        h.Network.Down.Clear();
        await h.Until(() => h.Platform.Played.Count == 2);
        Assert.Equal([Voice.Sentence("az", 1, false)!, Voice.Sentence("az", 1, true)!], h.Platform.Played);
    }

    [AvaloniaTheory]
    [InlineData("az")]
    [InlineData("en")]
    [InlineData("tr")]
    [InlineData("ru")]
    public void Every_language_has_its_recordings(string language)
    {
        Assert.True(Voice.IsAvailable(language));
        foreach (var n in new[] { 1, 2, 5, 12, 21, 345, 9999 })
        {
            // Never silent, and short enough for an alert.
            Assert.InRange(Voice.Sentence(language, n, false)!.Length / 2 / (double)Wave.Rate, 0.8, 8);
            Assert.NotNull(Voice.Sentence(language, n, true));
        }
    }

    [AvaloniaFact]
    public async Task Uplink_is_spoken_with_the_number_of_devices()
    {
        await using var h = await CableAsync();
        h.Main.Settings.SoundIndex = 3;
        foreach (var d in TestHost.Sample[..5]) h.Network.Down[d.Ip] = true;
        var expected = Voice.Sentence("en", 5, false)!;
        await h.Until(() => h.Platform.Played.LastOrDefault() is { } last && last.SequenceEqual(expected));
        Assert.InRange(h.Platform.Played.Count, 1, 2); // the first one can come before the last device is missed
        Assert.Equal(L.F("Alert.Uplink", 5), h.Main.Cable.Open[0].Heading);
    }

    private static DeviceRow Row(TestHost h, string ip) => h.Main.Devices.Rows.Single(r => r.Ip == ip);

    [AvaloniaFact]
    public async Task Ignored_device_makes_no_alert_but_stays_in_the_history()
    {
        await using var h = await CableAsync();
        var row = Row(h, "192.0.2.11");
        h.Main.Cable.Selected = row;
        h.Main.Cable.IgnoreCommand.Execute(null);
        h.Network.Down["192.0.2.11"] = true;
        await h.Until(() => row.IsOffline && h.Session.Db.GetEvents(9).Count == 1);
        h.Network.Down["192.0.2.20"] = true; // another device still makes its alert, and alone
        await h.Until(() => h.Main.Cable.Open.Count == 1);
        Assert.Equal("192.0.2.20", Assert.Single(h.Main.Cable.Open[0].Members).Ip);
        Assert.Equal([Voice.Sentence("az", 1, false)!], h.Platform.Played);
        Assert.False(row.IsAlarm);
        Assert.Equal(1, h.Session.OngoingOutages);
        Assert.True(h.Session.Db.GetDevices().Single(d => d.Ip == "192.0.2.11").Ignored);

        h.Main.Cable.IgnoreCommand.Execute(null);
        Assert.True(row.IsAlarm);
        h.Network.Down.TryRemove("192.0.2.11", out _);
        await h.Until(() => row.IsOnline);
        h.Network.Down["192.0.2.11"] = true;
        await h.Until(() => h.Main.Cable.Open.Any(a => a.Members.Contains(row)));
    }

    [AvaloniaFact]
    public async Task Ignoring_on_an_open_alert_takes_the_device_out_without_a_sound()
    {
        await using var h = await CableAsync();
        foreach (var ip in new[] { "192.0.2.11", "192.0.2.20" }) h.Network.Down[ip] = true;
        await h.Until(() => h.Main.Cable.Open.Count == 1 && h.Main.Cable.Open[0].Members.Count == 2);
        var (alert, sounds) = (h.Main.Cable.Open[0], h.Platform.Played.Count);
        alert.IgnoreCommand.Execute(Row(h, "192.0.2.11"));
        await h.Until(() => alert.Members.Count == 1);
        alert.IgnoreCommand.Execute(Row(h, "192.0.2.20"));
        await h.Until(() => h.Main.Cable.Open.Count == 0 && h.Main.Cable.Recent.Count == 0);
        Assert.Equal(sounds, h.Platform.Played.Count);
    }

    [AvaloniaFact]
    public async Task Note_is_saved_and_editing_keeps_the_ignored_mark()
    {
        await using var h = new TestHost(TestHost.Sample);
        var row = h.Main.Cable.Selected = Row(h, "192.0.2.11");
        h.Main.Cable.IgnoreCommand.Execute(null);
        h.Main.Cable.EditNoteCommand.Execute(null);
        var note = Assert.IsType<NoteDialog>(h.Main.Dialog);
        (note.Location, note.Note) = (" Port 12 ", "AP\r\nreception");
        note.OkCommand.Execute(null);
        Assert.Null(h.Main.Dialog);
        Assert.Equal("Port 12 · AP reception", row.Remark);
        h.Main.Cable.EditCommand.Execute(null);
        h.Main.Dialog!.OkCommand.Execute(null);
        Assert.True(h.Session.Db.GetDevices().Single(d => d.Ip == "192.0.2.11") is { Ignored: true, Location: "Port 12" });
    }

    [AvaloniaFact]
    public async Task Click_on_a_cable_tile_copies_the_address()
    {
        await using var h = new TestHost(TestHost.Sample);
        var w = h.Show();
        h.Main.PageIndex = 2;
        Dispatcher.UIThread.RunJobs();
        w.CaptureRenderedFrame();
        var tile = w.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.DataContext is DeviceRow { Ip: "192.0.2.11" });
        var at = tile.TranslatePoint(new Point(40, 30), w)!.Value;
        w.MouseDown(at, MouseButton.Right);
        w.MouseUp(at, MouseButton.Right);
        Assert.Equal("", h.Ui.Copied);
        Assert.Equal("192.0.2.11", h.Main.Cable.Selected?.Ip);
        tile.ContextMenu?.Close();
        w.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("192.0.2.11", h.Ui.Copied);
        Assert.Equal(L.F("Msg.CopiedText", "192.0.2.11"), h.Main.Notice);
        w.Close();
    }

    [AvaloniaFact]
    public async Task Silent_and_tone()
    {
        await using var h = await CableAsync();
        h.Main.Settings.SoundIndex = 0;
        h.Network.Down["192.0.2.11"] = true;
        await h.Until(() => h.Main.Cable.Open.Count == 1);
        Assert.Empty(h.Platform.Played);
        h.Main.Settings.SoundIndex = 1;
        h.Network.Down["192.0.2.1"] = true;
        await h.Until(() => h.Main.Cable.Recent.SelectMany(a => a.Members).Count() == 2);
        Assert.Equal([Wave.Drop], h.Platform.Played);
    }

    [Theory]
    [InlineData(1920, 1008, 1.5)] // 1920 x 1080 at 150 %: the window was higher than the screen
    [InlineData(1366, 728, 1.25)]
    [InlineData(1280, 672, 1.5)]
    [InlineData(3840, 2112, 1.0)]
    public void Window_stays_on_the_screen(int width, int height, double scale)
    {
        var area = new PixelRect(0, 0, width, height);
        foreach (var place in new PixelPoint?[] { null, new(-500, -49), new(width - 50, height - 50) })
        {
            var (size, p) = WindowPlacement.Fit(new Size(1180, 720), place, area, scale);
            Assert.True(p.X >= 0 && p.Y >= 0 && p.X + (size.Width + 16) * scale <= width + 1 && p.Y + (size.Height + 40) * scale <= height + 1);
        }
    }

    [AvaloniaFact]
    public async Task Window_size_is_remembered()
    {
        await using var h = new TestHost();
        var first = new MainWindow { DataContext = h.Main };
        var placement = new WindowPlacement(first, h.Session.Db);
        placement.Show();
        (first.Width, first.Height) = (1000, 600);
        Dispatcher.UIThread.RunJobs();
        first.WindowState = WindowState.Maximized;
        Dispatcher.UIThread.RunJobs();
        placement.Save();
        Assert.EndsWith(",1000,600,1", h.Session.Db.GetSetting("window"));

        first.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();
        placement.Show(); // from the tray
        Assert.Equal(WindowState.Maximized, first.WindowState);
        first.Hide();

        var second = new MainWindow { DataContext = h.Main };
        _ = new WindowPlacement(second, h.Session.Db);
        Assert.Equal((1000, 600, WindowState.Maximized), (second.Width, second.Height, second.WindowState));
    }

    [AvaloniaFact]
    public async Task Network_choice_fills_both_scans()
    {
        await using var h = new TestHost();
        var s = h.Main.Scan;
        Assert.Equal(2, s.Networks.Count);
        s.SelectedNetwork = s.Networks[1];
        Assert.Equal(("198.51.100.0/24", "198.51.100.0/24"), (s.Range, s.Nmap.Target));
        s.Range = "198.51.100.5";
        h.Main.PageIndex = 0;
        h.Main.PageIndex = 1;
        Assert.Equal("198.51.100.5", s.Range); // a typed range stays
    }

    [AvaloniaFact]
    public async Task Scan_shows_what_the_devices_are_and_adds_only_checked_ones()
    {
        await using var h = new TestHost(TestHost.Sample[0]);
        var s = h.Main.Scan;
        s.Range = "192.0.2.1,192.0.2.30-32";
        s.StartCommand.Execute(null);
        await h.Until(() => s.HasRun && !s.IsRunning, 15);
        Assert.Equal(["Example GPON (router)", "Example mobil cihaz", "Example", "Example"], s.Rows.Select(r => r.Product));
        Assert.Equal("Example GPON", h.Session.Db.GetDevices()[0].Model); // a known device learns it too
        s.Rows[1].IsChecked = true;
        s.AddAllCommand.Execute(null);
        Assert.Equal(["192.0.2.1", "192.0.2.30"], h.Session.Db.GetDevices().Select(d => d.Ip));
        Assert.Equal(DeviceKind.Phone, h.Session.Db.GetDevices()[1].Kind);
    }

    [AvaloniaFact]
    public async Task Nmap_options_are_in_words()
    {
        await using var h = new TestHost();
        h.Platform.Raw = false;
        var n = h.Main.Scan.Nmap;
        foreach (var language in L.Languages)
        {
            var texts = L.Read(language);
            foreach (var x in new[] { n.Profiles, n.Scans, n.Ports, n.Discovery, n.Speeds, n.Extras, n.Scripts }.SelectMany(l => l))
                Assert.True(texts.ContainsKey($"Nmap.{x.Id}") && texts.ContainsKey($"Nmap.{x.Id}.Hint"), $"{language} {x.Id}");
            foreach (var kind in Enum.GetNames<DeviceKind>().Skip(1)) Assert.True(texts.ContainsKey($"Kind.{kind}"), kind);
        }
        n.ProfileIndex = n.Profiles.ToList().FindIndex(p => p.Id == "Deep");
        Assert.True(n.Extras.Single(x => x.Id == "Services").IsOn);
        Assert.True(n.NeedsAdmin);
        n.Extras.Single(x => x.Id == "OsGuess").IsOn = false;
        n.Extras.Single(x => x.Id == "Route").IsOn = false;
        Assert.False(n.NeedsAdmin);
        Assert.Equal("Custom", n.Profiles[n.ProfileIndex].Id);
        n.PortsIndex = n.Ports.ToList().FindIndex(p => p.Id == "PortsCustom");
        n.CustomPorts = "22, 80";
        Assert.True(n.HasCustomPorts);
        Assert.Contains("22,80", NmapArguments.Build(n.Settings, Tip.Core.Net.IpRange.TryParse("192.0.2.1", null, out var r, out _) ? r! : null!));
    }

    [AvaloniaFact]
    public async Task Router_devices_are_added_with_port_and_vlan()
    {
        await using var h = new TestHost(TestHost.Sample[0]);
        var r = h.Main.Scan.Router;
        Assert.Equal("192.0.2.1", r.Address); // the gateway
        r.Show(new RouterSnapshot("Office", "hEX", "7.16", "", [
            new("192.0.2.1", "00:11:22:00:00:01", "", "", "", ""), new("192.0.2.40", "00:11:22:00:00:28", "AP", "ether2", "20", ""), new("", "00:11:22:00:00:29", "", "ether3", "", "")],
            [new("20", "cameras", "bridge", "", "192.0.2.1/24", "192.0.2.0/24")], []));
        Assert.True(r.Clients[0].IsAdded);
        Assert.Equal("Example", r.Clients[1].Vendor);
        r.AddCommand.Execute(null);
        var d = h.Session.Db.GetDevices();
        Assert.Equal(2, d.Count);
        Assert.Equal(("AP", "ether2", "VLAN 20"), (d[1].Name, d[1].Location, d[1].Group));
        h.Main.Scan.Mode = 2;
        r.ScanVlanCommand.Execute(r.Vlans[0]);
        Assert.Equal((0, "192.0.2.0/24"), (h.Main.Scan.Mode, h.Main.Scan.Range));
        r.OpenWinBoxCommand.Execute(null);
        Assert.Equal("winbox 192.0.2.1 admin", h.Platform.Opened);
    }

    [AvaloniaFact]
    public async Task Password_of_the_router_is_not_stored()
    {
        await using var h = new TestHost();
        var r = h.Main.Scan.Router;
        (r.Address, r.Password) = ("127.0.0.1", "secret-value");
        await r.ReadCommand.ExecuteAsync(null); // nothing listens there
        Assert.NotEmpty(r.Error);
        Assert.DoesNotContain(h.Session.Db.GetSettings(), x => x.Value.Contains("secret-value"));
    }
}
