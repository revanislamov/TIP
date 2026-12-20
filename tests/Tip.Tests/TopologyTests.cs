using Microsoft.Data.Sqlite;
using Tip.Core.Data;
using Tip.Core.Topology;

namespace Tip.Tests;

public sealed class TopologyTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("tip-map-").FullName;
    public void Dispose() { SqliteConnection.ClearAllPools(); Directory.Delete(_dir, true); }
    private string File(string name) => Path.Combine(_dir, name);

    private static MapNode N(long id, long parent = 0, DeviceKind kind = DeviceKind.Camera) => new(id, parent, kind, $"n{id}");

    // router 1 - switch 2 - cameras 3, 4; router 1 - switch without address -1 - camera 5; camera 6 alone
    private static NetworkMap Sample() => new([N(1, 0, DeviceKind.Router), N(2, 1, DeviceKind.Switch), N(3, 2), N(4, 2), N(-1, 1, DeviceKind.Switch), N(5, -1), N(6)]);

    [Fact]
    public void Tree_knows_what_is_behind_a_switch()
    {
        var m = Sample();
        Assert.Equal([1], m.Roots.Select(n => n.Id));
        Assert.Equal([6], m.Loose.Select(n => n.Id));
        Assert.Equal([3, 4], m.Below(2).Order());
        Assert.Equal(5, m.Below(1).Count());
        Assert.Equal(2, m.CommonParent([3, 4]));
        Assert.Equal(1, m.CommonParent([3, 5]));
        Assert.Equal(0, m.CommonParent([3, 6]));
    }

    [Fact]
    public void Numbers_in_names_are_sorted_as_numbers() =>
        Assert.Equal(["cam 2", "Cam 10"], new NetworkMap([N(1, 0, DeviceKind.Switch), N(2, 1) with { Title = "Cam 10" }, N(3, 1) with { Title = "cam 2" }]).ChildrenOf(1).Select(n => n.Title));

    [Fact]
    public void Fault_is_at_the_first_dead_node()
    {
        var m = Sample();
        Assert.Equal(2, m.CauseOf(3, id => id is 2 or 3 or 4));
        Assert.Equal(3, m.CauseOf(3, id => id is 3));
        Assert.Equal(1, m.CauseOf(5, id => id != 6));
    }

    [Fact]
    public void Loops_are_refused_and_broken_data_is_survived()
    {
        var m = Sample();
        Assert.False(m.CanAttach(1, 3));
        Assert.False(m.CanAttach(2, 2));
        Assert.True(m.CanAttach(6, 3));
        Assert.True(m.CanAttach(3, 0));
        var broken = new NetworkMap([N(1, 2), N(2, 1), N(3, 3), N(4, 99)]);
        Assert.Equal(4, new MapLayout(broken, new HashSet<long>()).Nodes.Count);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(5, 48)]
    [InlineData(12, 30)]
    public void Tiles_never_overlap(int switches, int devices)
    {
        var nodes = new List<MapNode> { N(1, 0, DeviceKind.Router) };
        for (var s = 0; s < switches; s++)
        {
            nodes.Add(N(1000 + s, s > 2 ? 1000 + s - 2 : 1, DeviceKind.Switch));
            for (var d = 0; d < devices - s; d++) nodes.Add(N(2000 + s * 100 + d, 1000 + s));
        }
        for (var i = 0; i < 25; i++) nodes.Add(N(9000 + i));
        var layout = new MapLayout(new NetworkMap(nodes), new HashSet<long>());
        Assert.Equal(nodes.Count, layout.Nodes.Count);
        var placed = layout.Nodes.OrderBy(n => n.Y).ToList();
        for (var i = 0; i < placed.Count; i++)
            for (var j = i + 1; j < placed.Count && placed[j].Y < placed[i].Y + MapLayout.Height; j++)
                Assert.True(Math.Abs(placed[i].X - placed[j].X) >= MapLayout.Width, $"{placed[i].Node.Id} {placed[j].Node.Id}");
        Assert.All(placed, n => Assert.InRange(n.X, 0, layout.TotalWidth - MapLayout.Width));
    }

    [Fact]
    public void Collapsed_branch_tells_how_much_is_hidden()
    {
        var layout = new MapLayout(Sample(), new HashSet<long> { 1 });
        Assert.Equal([1, 6], layout.Nodes.Select(n => n.Node.Id));
        Assert.Equal(5, layout.Nodes[0].Hidden);
    }

    [Fact]
    public void Cables_are_kept_and_cut_when_their_switch_is_deleted()
    {
        long camera;
        using (var db = new TipDatabase(File("a.db")))
        {
            var hub = db.AddHub("SW-1");
            Assert.True(hub.Id < 0);
            Assert.Equal(hub.Id, db.AddHub("SW-1").Id);
            camera = db.AddDevice(new Device { Ip = "192.0.2.5", Parent = hub.Id, Port = "7" }).Id;
        }
        using var again = new TipDatabase(File("a.db"));
        var sw = Assert.Single(again.GetHubs());
        Assert.Equal((sw.Id, "7"), (again.GetDevices()[0].Parent, again.GetDevices()[0].Port));
        again.UpdateHub(sw with { Parent = camera });
        again.DeleteHub(sw.Id);
        Assert.Equal((0L, ""), (again.GetDevices()[0].Parent, again.GetDevices()[0].Port));
        Assert.Empty(again.GetHubs());

        var router = again.AddDevice(new Device { Ip = "192.0.2.1" });
        again.UpdateDevice(again.GetDevices().Single(d => d.Id == camera) with { Parent = router.Id });
        again.DeleteDevices([router.Id]);
        Assert.Equal(0, Assert.Single(again.GetDevices()).Parent);
    }

    [Fact]
    public void Data_of_version_3_is_upgraded()
    {
        using (var db = new TipDatabase(File("old.db"))) db.AddDevice(new Device { Ip = "192.0.2.5", Name = "Kassa", Ignored = true });
        using (var c = new SqliteConnection($"Data Source={File("old.db")}"))
        {
            c.Open();
            var k = c.CreateCommand();
            k.CommandText = "ALTER TABLE devices DROP COLUMN parent; ALTER TABLE devices DROP COLUMN port; DROP TABLE hubs; PRAGMA user_version=3";
            k.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();
        using var now = new TipDatabase(File("old.db"));
        var d = Assert.Single(now.GetDevices());
        Assert.Equal(("Kassa", true, 0L, ""), (d.Name, d.Ignored, d.Parent, d.Port));
        Assert.Empty(now.GetHubs());
        Assert.True(System.IO.File.Exists(File("old.db.v3.bak")));
    }

    [Fact]
    public void Backup_keeps_the_cables()
    {
        using var a = new TipDatabase(File("a.db"));
        var router = a.AddDevice(new Device { Ip = "192.0.2.1", Kind = DeviceKind.Router });
        var hub = a.AddHub("Anbar");
        a.UpdateHub(hub with { Parent = router.Id, Port = "2" });
        a.AddDevice(new Device { Ip = "192.0.2.5", Parent = hub.Id, Port = "7" });
        using var s = new MemoryStream();
        Backup.Export(a, s);
        s.Position = 0;
        using var b = new TipDatabase(File("b.db"));
        b.AddDevice(new Device { Ip = "192.0.2.99" }); // the ids are not those of the first computer
        Backup.Import(b, s);
        var devices = b.GetDevices().ToDictionary(d => d.Ip);
        var copy = Assert.Single(b.GetHubs());
        Assert.Equal(("Anbar", devices["192.0.2.1"].Id, "2"), (copy.Name, copy.Parent, copy.Port));
        Assert.Equal((copy.Id, "7"), (devices["192.0.2.5"].Parent, devices["192.0.2.5"].Port));
    }
}
