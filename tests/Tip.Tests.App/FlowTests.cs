using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;
using Tip.App.Services;
using Tip.App.ViewModels;
using Tip.App.Views;
using Tip.Core.Data;

namespace Tip.Tests.App;

public class FlowTests
{
    [Fact]
    public void Both_languages_have_the_same_texts()
    {
        var az = L.Read("az");
        var en = L.Read("en");
        Assert.Equal(az.Keys.Order(), en.Keys.Order());
        static string Slots(string t) => string.Join(',', Regex.Matches(t, @"\{\d\}").Select(m => m.Value).Distinct().Order());
        foreach (var (key, text) in az) Assert.True(Slots(text) == Slots(en[key]), key);
    }

    [AvaloniaFact]
    public async Task Unplugged_cable_opens_a_card_and_keeps_the_location()
    {
        await using var h = new TestHost(TestHost.Sample);
        var alerts = new AlertWindow(h.Main.Cable, false);
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 7);

        h.Network.Down["192.0.2.11"] = true;
        await h.Until(() => h.Main.Cable.Open.Count == 1);
        var card = h.Main.Cable.Open[0];
        Assert.True(alerts.IsVisible);
        Assert.Equal("Kassa", card.Title);
        Assert.False(card.IsSwitch);
        Assert.Single(h.Platform.Played);
        card.Members[0].Location = "Port 7";
        Assert.Equal("Port 7", h.Session.Db.GetDevices().Single(d => d.Ip == "192.0.2.11").Location);

        h.Network.Down.Clear();
        await h.Until(() => card.IsResolved);
        Assert.Equal(2, h.Platform.Played.Count);
        await h.Until(() => h.Session.Db.GetEvents(9) is [{ ReturnedAt: not null }]);
        card.CloseCommand.Execute(null);
        Assert.False(alerts.IsVisible);
        Assert.Single(h.Main.Cable.Recent);
    }

    [AvaloniaFact]
    public async Task Devices_behind_a_switch_give_one_card_and_one_sound()
    {
        await using var h = new TestHost(TestHost.Sample);
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 7);
        foreach (var ip in new[] { "192.0.2.20", "192.0.2.21", "192.0.2.30" }) h.Network.Down[ip] = true;
        await h.Until(() => h.Main.Cable.Open.Count > 0);
        await h.Until(() => h.Main.Cable.Open[0].Members.Count == 3);
        Assert.Single(h.Main.Cable.Open);
        Assert.True(h.Main.Cable.Open[0].IsSwitch);
        Assert.Single(h.Platform.Played);
    }

    [AvaloniaFact]
    public async Task Normal_mode_opens_no_card_but_writes_history()
    {
        await using var h = new TestHost(TestHost.Sample[0]);
        h.Session.Monitor.Start();
        await h.Until(() => h.Main.Devices.OnlineCount == 1);
        h.Network.Down["192.0.2.1"] = true;
        await h.Until(() => h.Main.HasOutage && h.Session.Db.GetEvents(9).Count == 1, 20);
        Assert.Empty(h.Main.Cable.Open);
    }

    [AvaloniaFact]
    public async Task Search_and_filters()
    {
        await using var h = new TestHost(TestHost.Sample);
        h.Session.Monitor.Start();
        await h.Until(() => h.Main.Devices.Rows.All(r => r.Mac.Length > 0));
        var d = h.Main.Devices;
        int Found(string s) { d.Search = s; return d.View.Count; }
        Assert.Equal(2, Found("kamera"));
        Assert.Equal(1, Found("port 12"));
        Assert.Equal(1, Found("kartric"));
        Assert.Equal(7, Found("example networks"));
        Assert.Equal(1, Found("0011-2200-000A"));
        Assert.Equal(0, Found("yoxdur"));
        Assert.True(d.NoMatch);
        d.ClearFilterCommand.Execute(null);
        d.GroupIndex = d.Groups.IndexOf("Ofis");
        Assert.Equal(2, d.View.Count);
        d.StatusFilter = 2;
        Assert.Empty(d.View);
    }

    [AvaloniaFact]
    public async Task Add_edit_delete_and_bulk()
    {
        await using var h = new TestHost(TestHost.Sample);
        var m = h.Main;
        m.AddDeviceCommand.Execute(null);
        var add = Assert.IsType<DeviceDialog>(m.Dialog);
        add.Ip = "192.0.2.999"; add.OkCommand.Execute(null);
        Assert.NotEmpty(add.Error);
        add.Ip = "192.0.2.1"; add.OkCommand.Execute(null);
        Assert.Same(add, m.Dialog);
        add.Ip = " 192.0.2.77 "; add.Name = "Yeni"; add.OkCommand.Execute(null);
        Assert.Null(m.Dialog);

        m.Devices.Selected = m.Devices.Rows.Single(r => r.Ip == "192.0.2.77");
        m.Devices.SelectedRows = [m.Devices.Selected];
        m.Devices.EditCommand.Execute(null);
        ((DeviceDialog)m.Dialog!).Ip = "192.0.2.78";
        m.Dialog.OkCommand.Execute(null);
        Assert.Contains(h.Session.Db.GetDevices(), d => d is { Ip: "192.0.2.78", Name: "Yeni" });

        m.Devices.DeleteCommand.Execute(null);
        m.Dialog!.OkCommand.Execute(null);
        Assert.Equal(7, h.Session.Db.GetDevices().Count);

        m.Devices.BulkCommand.Execute(null);
        ((BulkDialog)m.Dialog!).Text = "IP\tAd\n192.0.2.80\tA\n192.0.2.1\tB\n192.0.2.81\tC";
        m.Dialog.OkCommand.Execute(null);
        Assert.Equal(9, m.Devices.Rows.Count);
    }

    [AvaloniaFact]
    public async Task Export_import_and_language()
    {
        await using var h = new TestHost(TestHost.Sample);
        await h.Main.Devices.ExportListCommand.ExecuteAsync(null);
        var csv = Encoding.UTF8.GetString(h.Ui.Saved.ToArray());
        Assert.StartsWith("\uFEFFIP,Ad,Qrup", csv);
        Assert.Contains("Əsas switch", csv);

        h.Main.Settings.LanguageIndex = 1;
        Assert.Equal("Devices", Avalonia.Application.Current!.Resources["Nav.Devices"]);
        Assert.Equal("All groups", h.Main.Devices.Groups[0]);

        h.Ui.ToOpen = new MemoryStream("broken"u8.ToArray());
        await h.Main.Settings.ImportCommand.ExecuteAsync(null);
        Assert.Equal(L.T("Msg.ImportDamaged"), h.Main.Notice);
        h.Ui.ToOpen = new MemoryStream("""{"format":"tip-backup","version":1,"devices":[{"ip":"192.0.2.1","name":"New"},{"ip":"192.0.2.99"}],"settings":{"language":"az"}}"""u8.ToArray());
        await h.Main.Settings.ImportCommand.ExecuteAsync(null);
        Assert.Equal(8, h.Main.Devices.Rows.Count);
        Assert.Contains(h.Main.Devices.Rows, r => r is { Ip: "192.0.2.1", Name: "New" });
        Assert.Equal("az", L.Current);
    }

    [AvaloniaFact]
    public async Task Scan_finds_and_adds()
    {
        await using var h = new TestHost(TestHost.Sample[0]);
        var s = h.Main.Scan;
        Assert.Equal("192.0.2.0/24", s.Range);
        s.Range = "1-5"; // short form, uses the local network
        s.StartCommand.Execute(null);
        await h.Until(() => s.HasRun && !s.IsRunning, 15);
        Assert.Equal(5, s.Rows.Count);
        Assert.True(s.Rows[0].IsAdded);
        s.AddAllCommand.Execute(null);
        Assert.Equal(5, h.Main.Devices.Rows.Count);
        s.Range = "300"; s.StartCommand.Execute(null);
        Assert.NotEmpty(s.Error);
        s.Range = "198.18.0.0/18"; s.StartCommand.Execute(null);
        Assert.IsType<ConfirmDialog>(h.Main.Dialog);
    }
}
