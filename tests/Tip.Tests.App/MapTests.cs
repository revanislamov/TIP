using System.Text;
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
using Tip.Core.Data;

namespace Tip.Tests.App;

public class MapTests
{
    private static DeviceRow Row(TestHost h, string ip) => h.Main.Devices.Rows.Single(r => r.Ip == ip);

    [AvaloniaFact]
    public void Every_kind_of_device_has_an_icon()
    {
        foreach (var kind in Enum.GetValues<DeviceKind>().Where(k => k != DeviceKind.Dvr))
            Assert.True(Application.Current!.TryGetResource($"Kind.{kind}.Icon", null, out _), $"{kind}");
    }

    [AvaloniaFact]
    public async Task Device_is_dragged_onto_its_switch()
    {
        await using var h = new TestHost(TestHost.Sample);
        var w = h.Show(1180, 720);
        var sw = h.Session.AddHub("SW-1");
        h.Main.PageIndex = 3;
        h.Main.Map.Refresh();
        Dispatcher.UIThread.RunJobs();
        w.CaptureRenderedFrame();
        var canvas = w.GetVisualDescendants().OfType<MapCanvas>().Single();
        canvas.Fit();
        Point At(long id) => canvas.TranslatePoint(canvas.CentreOf(id), w)!.Value;
        var camera = Row(h, "192.0.2.20");
        var (from, to) = (At(camera.Id), At(sw.Id));
        w.MouseDown(from, MouseButton.Left);
        w.MouseMove(from + new Vector(10, 0));
        w.MouseMove(to);
        w.MouseUp(to, MouseButton.Left);
        Assert.Equal(sw.Id, camera.Device.Parent);
        Assert.Equal("SW-1", camera.Uplink);
        Assert.Equal(sw.Id, h.Session.Db.GetDevices().Single(d => d.Ip == "192.0.2.20").Parent);

        // A double click opens the form of the device.
        Dispatcher.UIThread.RunJobs();
        w.MouseDown(At(camera.Id), MouseButton.Left);
        w.MouseUp(At(camera.Id), MouseButton.Left);
        w.MouseDown(At(camera.Id), MouseButton.Left);
        w.MouseUp(At(camera.Id), MouseButton.Left);
        var form = Assert.IsType<DeviceDialog>(h.Main.Dialog);
        Assert.Equal(sw.Id, form.Parent.Id);
        form.Port = "7";
        form.OkCommand.Execute(null);
        Assert.Equal(L.F("Map.PortOf", "SW-1", "7"), camera.Uplink);
        w.Close();
    }

    [AvaloniaFact]
    public async Task Several_devices_go_to_a_new_switch_and_it_is_deleted_again()
    {
        await using var h = new TestHost(TestHost.Sample);
        var m = h.Main;
        Row(h, "192.0.2.20").IsChecked = Row(h, "192.0.2.21").IsChecked = true;
        m.Devices.AttachCommand.Execute(null);
        var link = Assert.IsType<LinkDialog>(m.Dialog);
        link.NewSwitch = "Anbar SW";
        link.OkCommand.Execute(null);
        var hub = Assert.Single(h.Session.Hubs);
        Assert.Equal(hub.Id, Row(h, "192.0.2.21").Device.Parent);

        m.Map.SelectMany([hub.Id]);
        m.Map.Attach([hub.Id], Row(h, "192.0.2.2").Id, "24");
        Assert.Equal(3, m.Map.Network.Below(Row(h, "192.0.2.2").Id).Count());
        m.Map.Attach([Row(h, "192.0.2.2").Id], Row(h, "192.0.2.21").Id, null); // a loop
        Assert.Equal(0, Row(h, "192.0.2.2").Device.Parent);

        m.Map.DeleteHubCommand.Execute(null);
        m.Dialog!.OkCommand.Execute(null);
        Assert.Empty(h.Session.Hubs);
        Assert.Equal((0L, ""), (Row(h, "192.0.2.21").Device.Parent, Row(h, "192.0.2.21").Uplink));
    }

    [AvaloniaFact]
    public async Task Dead_switch_is_the_fault_and_not_its_devices()
    {
        await using var h = new TestHost(TestHost.Sample);
        var m = h.Main.Map;
        var hub = h.Session.AddHub("SW-1");
        m.Refresh();
        m.Attach([Row(h, "192.0.2.20").Id, Row(h, "192.0.2.21").Id], hub.Id, null);
        foreach (var ip in new[] { "192.0.2.20", "192.0.2.21", "192.0.2.30" }) h.Network.Down[ip] = true;
        h.Session.Monitor.Start();
        await h.Until(() => h.Main.Devices.OfflineCount == 3 && h.Main.Devices.OnlineCount == 4);
        m.Tick();
        Assert.Equal([(hub.Id, 2), (Row(h, "192.0.2.30").Id, 0)], m.Faults.Select(f => (f.Id, f.Behind)));
        Assert.True(m.LabelOf(hub.Id).IsCause);
        Assert.False(m.LabelOf(Row(h, "192.0.2.20").Id).IsCause);
    }

    [AvaloniaFact]
    public async Task Groups_are_made_renamed_and_deleted()
    {
        await using var h = new TestHost(TestHost.Sample);
        var d = h.Main.Devices;
        GroupsDialog Open() { d.ManageGroupsCommand.Execute(null); return Assert.IsType<GroupsDialog>(h.Main.Dialog); }
        var g = Open();
        g.NewName = "Anbar";
        g.AddCommand.Execute(null);
        g.Lines.Single(l => l.Name == "Ofis").Name = "Baş ofis";
        g.Lines.Single(l => l.Name == "Kameralar").RemoveCommand.Execute(null);
        g.OkCommand.Execute(null);
        Assert.Equal("Baş ofis", Row(h, "192.0.2.11").Group);
        Assert.Equal("", Row(h, "192.0.2.20").Group);
        Assert.Contains("Anbar", d.GroupNames); // an empty group stays
        Assert.DoesNotContain("Kameralar", d.GroupNames);
        Assert.DoesNotContain("Ofis", d.GroupNames);
        Assert.Equal(7, d.Rows.Count);
        Assert.Contains(Open().Lines, l => l is { Name: "Anbar", Count: 0 });
    }

    [AvaloniaFact]
    public async Task Double_click_on_a_cable_tile_opens_the_form_and_the_list_can_be_hidden()
    {
        await using var h = new TestHost(TestHost.Sample);
        var w = h.Show(1180, 720);
        h.Main.PageIndex = 2;
        Dispatcher.UIThread.RunJobs();
        w.CaptureRenderedFrame();
        var tile = w.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.DataContext is DeviceRow { Ip: "192.0.2.11" });
        var at = tile.TranslatePoint(new Point(40, 30), w)!.Value;
        double Wall() => w.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Wall").Bounds.Width;
        var narrow = Wall();
        for (var i = 0; i < 2; i++) { w.MouseDown(at, MouseButton.Left); w.MouseUp(at, MouseButton.Left); }
        Assert.Equal("192.0.2.11", Assert.IsType<DeviceDialog>(h.Main.Dialog).Ip);
        h.Main.Dialog.Cancel();

        h.Main.Cable.ToggleRecentCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        w.CaptureRenderedFrame();
        Assert.False(h.Main.Cable.ShowsRecent);
        Assert.True(Wall() > narrow + 200);
        Assert.Equal("1", h.Session.Db.GetSetting("cable.recent.hidden"));
        w.Close();
    }

    [AvaloniaFact]
    public async Task Report_has_the_map_and_no_foreign_code()
    {
        await using var h = new TestHost([.. TestHost.Sample, new Device { Ip = "192.0.2.50", Name = "<script>x</script>", Note = "a & b" }]);
        var hub = h.Session.AddHub("SW <1>");
        h.Main.Map.Refresh();
        h.Main.Map.Attach([Row(h, "192.0.2.50").Id], hub.Id, "3");
        await h.Main.ReportCommand.ExecuteAsync(null);
        var html = Encoding.UTF8.GetString(h.Ui.Saved.ToArray());
        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("http", html); // loads nothing
        Assert.Contains("SW &lt;1&gt;", html);
        Assert.Contains("<svg", html);
        Assert.All(TestHost.Sample, d => Assert.Contains($">{d.Ip}<", html));
        if (Environment.GetEnvironmentVariable("TIP_SHOTS") is { } folder) File.WriteAllText(Path.Combine(folder, "report.html"), html);
    }
}
