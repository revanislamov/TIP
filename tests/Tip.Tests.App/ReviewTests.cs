using System.Globalization;
using System.Text;
using Avalonia.Headless.XUnit;
using Tip.App.Services;
using Tip.App.ViewModels;

namespace Tip.Tests.App;

/// <summary>Defects found in code review that must not come back.</summary>
public class ReviewTests
{
    private static async Task<TestHost> Unplugged(string ip)
    {
        var h = new TestHost(TestHost.Sample);
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 7);
        h.Network.Down[ip] = true;
        await h.Until(() => h.Main.Cable.Open.Count == 1);
        return h;
    }

    [AvaloniaFact]
    public async Task Recent_list_turns_green_after_cable_mode_was_stopped()
    {
        await using var h = await Unplugged("192.0.2.11");
        h.Main.Cable.ToggleCommand.Execute(null);
        h.Network.Down.Clear();
        await h.Until(() => h.Main.Cable.Recent[0].IsResolved);
        Assert.Empty(h.Main.Cable.Open);
        Assert.Single(h.Platform.Played); // only the drop
    }

    [AvaloniaFact]
    public async Task Typing_on_an_alert_card_keeps_imported_data()
    {
        await using var h = await Unplugged("192.0.2.11");
        h.Ui.ToOpen = new MemoryStream("""{"format":"tip-backup","version":1,"devices":[{"ip":"192.0.2.11","name":"New","note":"NOTE"}],"settings":{}}"""u8.ToArray());
        await h.Main.Settings.ImportCommand.ExecuteAsync(null);
        h.Main.Cable.Open[0].Members[0].Location = "Port 7";
        var d = h.Session.Db.GetDevices().Single(x => x.Ip == "192.0.2.11");
        Assert.Equal(("New", "NOTE", "Port 7"), (d.Name, d.Note, d.Location));
    }

    [AvaloniaFact]
    public async Task Deleting_an_offline_device_closes_its_history_entry()
    {
        await using var h = await Unplugged("192.0.2.11");
        h.Session.Delete([h.Main.Devices.Rows.Single(r => r.Ip == "192.0.2.11").Id]);
        await h.Until(() => h.Session.Db.GetEvents(9).Single().Interrupted && h.Session.OngoingOutages == 0);
    }

    [AvaloniaFact]
    public async Task Nmap_failure_stays_visible()
    {
        await using var h = new TestHost(TestHost.Sample);
        var nmap = h.Main.Scan.Nmap;
        h.Platform.NmapPath = Path.Combine(h.Folder, "missing-nmap");
        nmap.RecheckCommand.Execute(null);
        nmap.Target = "192.0.2.1";
        await nmap.StartCommand.ExecuteAsync(null);
        var text = nmap.Summary;
        Assert.StartsWith(L.F("Nmap.Failed", ""), text);
        h.Main.RefreshTexts();
        Assert.Equal(text, nmap.Summary);
        Assert.False(nmap.IsRunning);
    }

    [AvaloniaFact]
    public async Task Search_ignores_case_on_azerbaijani_windows()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("az-Latn-AZ");
        await using var h = new TestHost(new Core.Data.Device { Ip = "192.0.2.1", Name = "Intel IP Camera" }, new Core.Data.Device { Ip = "192.0.2.2", Name = "İstanbul" });
        Assert.True(h.Main.Devices.Rows[0].Matches("intel ip"));
        Assert.True(h.Main.Devices.Rows[1].Matches("istanbul"));
    }
}
