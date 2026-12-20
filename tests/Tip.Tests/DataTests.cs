using Microsoft.Data.Sqlite;
using Tip.Core.Data;

namespace Tip.Tests;

public sealed class DataTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("tip-test-").FullName;
    private string DbPath => Path.Combine(_dir, "tip.db");
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    public void Dispose() { SqliteConnection.ClearAllPools(); Directory.Delete(_dir, true); }

    [Fact]
    public void Devices_survive_reopen()
    {
        using (var db = new TipDatabase(DbPath))
        {
            var d = db.AddDevice(new Device { Ip = "192.0.2.5", Name = "Şəbəkə", Location = "Port 4" });
            db.UpdateDevice(d with { Note = "qeyd" });
        }
        using var again = new TipDatabase(DbPath);
        var r = Assert.Single(again.GetDevices());
        Assert.Equal(("Şəbəkə", "Port 4", "qeyd"), (r.Name, r.Location, r.Note));
    }

    [Fact]
    public void Same_ip_is_refused()
    {
        using var db = new TipDatabase(DbPath);
        db.AddDevice(new Device { Ip = "192.0.2.5" });
        Assert.Throws<DuplicateIpException>(() => db.AddDevice(new Device { Ip = "192.0.2.5" }));
    }

    [Fact]
    public void Events_keep_name_after_delete_and_open_ones_are_closed_on_start()
    {
        using (var db = new TipDatabase(DbPath))
        {
            var d = db.AddDevice(new Device { Ip = "192.0.2.5", Name = "A" });
            var e = db.AddDrop(d, T0, "g");
            db.CloseDrop(e, T0.AddSeconds(30));
            db.AddDrop(d, T0.AddHours(1), null);
            db.DeleteDevices([d.Id]);
        }
        using var again = new TipDatabase(DbPath);
        var events = again.GetEvents(100);
        Assert.Equal(2, events.Count);
        Assert.True(events[0].Interrupted);
        Assert.Equal("A", events[1].Name);
        Assert.Equal(TimeSpan.FromSeconds(30), events[1].Duration);
    }

    [Fact]
    public void Data_of_version_1_is_copied_and_upgraded()
    {
        using (var c = new SqliteConnection($"Data Source={DbPath}"))
        {
            c.Open();
            var k = c.CreateCommand();
            k.CommandText = """
                CREATE TABLE devices(id INTEGER PRIMARY KEY AUTOINCREMENT, ip TEXT NOT NULL UNIQUE, name TEXT NOT NULL, grp TEXT NOT NULL, note TEXT NOT NULL, location TEXT NOT NULL, mac TEXT NOT NULL);
                CREATE TABLE events(id INTEGER PRIMARY KEY AUTOINCREMENT, device_id INTEGER NOT NULL, ip TEXT NOT NULL, name TEXT NOT NULL, dropped_at INTEGER NOT NULL, returned_at INTEGER, alert_id TEXT, interrupted INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                INSERT INTO devices(ip,name,grp,note,location,mac) VALUES("192.0.2.5","Kassa","","","Port 4","");
                PRAGMA user_version=1;
                """.Replace("\"", "'");
            k.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();
        using var db = new TipDatabase(DbPath);
        var d = Assert.Single(db.GetDevices());
        Assert.Equal(("Kassa", "Port 4", "", DeviceKind.Unknown), (d.Name, d.Location, d.Model, d.Kind));
        db.UpdateDevice(d with { Model = "Example", Kind = DeviceKind.Router });
        Assert.Equal(("Example", DeviceKind.Router), (db.GetDevices()[0].Model, db.GetDevices()[0].Kind));
        Assert.False(db.GetDevices()[0].Ignored);
        Assert.True(File.Exists(DbPath + ".v1.bak"));
    }

    [Fact]
    public void Newer_database_is_not_touched()
    {
        using (new TipDatabase(DbPath)) { }
        using (var c = new SqliteConnection($"Data Source={DbPath}")) { c.Open(); var k = c.CreateCommand(); k.CommandText = "PRAGMA user_version=99"; k.ExecuteNonQuery(); }
        Assert.Throws<NewerDataException>(() => new TipDatabase(DbPath));
    }

    [Fact]
    public void Paste_from_excel()
    {
        var text = "Ad\tIP\tQrup\tYer\r\nPrinter\t 192.0.2.5 \tOfis\tPort 1\r\n\r\nKamera\t192.0.2.6\t\t\r\nX\tabc\t\t\r\nDup\t192.0.2.5\t\t\r\nVar\t192.0.2.9\t\t\r\n";
        var r = DeviceListParser.Parse(text, new HashSet<string> { "192.0.2.9" });
        Assert.Equal(2, r.Accepted.Count);
        Assert.Equal(("192.0.2.5", "Printer", "Ofis", "Port 1"), (r.Accepted[0].Ip, r.Accepted[0].Name, r.Accepted[0].Group, r.Accepted[0].Location));
        Assert.Equal([RejectReason.NoIp, RejectReason.Duplicate, RejectReason.AlreadyExists], r.Rejected.Select(x => x.Reason));
        Assert.Equal(5, r.Rejected[0].Line);
    }

    [Theory]
    [InlineData("192.0.2.1", "", "")]
    [InlineData("192.0.2.1 Baş switch", "Baş switch", "")]
    [InlineData("192.0.2.1;Router;Ofis", "Router", "Ofis")]
    [InlineData("Router,192.0.2.1,Ofis", "Router", "Ofis")]
    public void Paste_plain_lines(string line, string name, string group)
    {
        var d = Assert.Single(DeviceListParser.Parse(line, new HashSet<string>()).Accepted);
        Assert.Equal((name, group), (d.Name, d.Group));
    }

    [Fact]
    public void Csv_is_safe_for_excel()
    {
        using var s = new MemoryStream();
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Csv.Write(s, [["Ad", "Qeyd"], ["Şəkil \"1\"", "=cmd()"], ["a;b,c", "-5\nx"]]);
        var b = s.ToArray();
        Assert.Equal([0xEF, 0xBB, 0xBF], b[..3]);
        var text = System.Text.Encoding.UTF8.GetString(b, 3, b.Length - 3);
        Assert.Contains("\"Şəkil \"\"1\"\"\"", text);
        Assert.Contains("'=cmd()", text);
        var rows = Csv.Read(new StringReader(text)).ToList();
        Assert.Equal("a;b,c", rows[2][0]);
    }

    [Fact]
    public void Backup_round_trip_merges_by_ip()
    {
        using var a = new TipDatabase(DbPath);
        a.AddDevice(new Device { Ip = "192.0.2.5", Name = "A", Ignored = true });
        a.SetSetting("theme", "dark");
        using var s = new MemoryStream();
        Backup.Export(a, s);
        s.Position = 0;
        using var b = new TipDatabase(Path.Combine(_dir, "b.db"));
        b.AddDevice(new Device { Ip = "192.0.2.5", Name = "old" });
        b.AddDevice(new Device { Ip = "192.0.2.6", Name = "stay" });
        Backup.Import(b, s);
        Assert.Equal(["A", "stay"], b.GetDevices().Select(d => d.Name));
        Assert.Equal([true, false], b.GetDevices().Select(d => d.Ignored));
        Assert.Equal("dark", b.GetSetting("theme"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"format\":\"tip-backup\",\"version\":99,\"devices\":[],\"settings\":{}}")]
    [InlineData("{\"format\":\"tip-backup\",\"version\":1,\"devices\":[{\"ip\":\"192.0.2.7\"},{\"ip\":\"bad\"}],\"settings\":{}}")]
    [InlineData("{\"format\":\"tip-backup\",\"version\":1,\"devices\":[{\"ip\":\"192.0.2.7\"},null],\"settings\":{}}")]
    public void Bad_backup_changes_nothing(string json)
    {
        using var db = new TipDatabase(DbPath);
        db.AddDevice(new Device { Ip = "192.0.2.5" });
        Assert.Throws<BackupException>(() => Backup.Import(db, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))));
        Assert.Single(db.GetDevices());
    }

    [Fact]
    public void Csv_uses_the_list_separator_of_the_region()
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("az-Latn-AZ");
        using var s = new MemoryStream();
        Csv.Write(s, [["IP", "Ad", "Qeyd"], ["192.0.2.5", "a,b", "c;d"]]);
        var text = System.Text.Encoding.UTF8.GetString(s.ToArray()).TrimStart('\uFEFF');
        Assert.Equal("IP;Ad;Qeyd\r\n192.0.2.5;\"a,b\";\"c;d\"\r\n", text);
        var d = Assert.Single(DeviceListParser.Parse(text, new HashSet<string>()).Accepted);
        Assert.Equal(("a,b", "c;d"), (d.Name, d.Note));
    }

    [Theory]
    [InlineData("IP,Ad,Qeyd\n192.0.2.5,Kamera,\"a;b\"", "Kamera", "a;b")]
    [InlineData("IP\tAd\tQeyd\r\n192.0.2.5\tK\t\"line1\nline2\"\r\n", "K", "line1 line2")]
    [InlineData("IP;Ad;Qeyd\n192.0.2.5;Monitor 19\";\"say \"\"hi\"\"\"", "Monitor 19\"", "say \"hi\"")]
    [InlineData("IP\tAd\tQeyd\n192.0.2.5\t\"lone\tx", "\"lone", "x")]
    [InlineData("IP;Ad;Qeyd\n192.0.2.5;;a,b", "", "a,b")]
    public void List_keeps_quoted_cells(string text, string name, string note)
    {
        var r = DeviceListParser.Parse(text, new HashSet<string>());
        Assert.Empty(r.Rejected);
        var d = Assert.Single(r.Accepted);
        Assert.Equal((name, note), (d.Name, d.Note));
    }

    [Fact]
    public void List_reports_the_line_after_a_cell_with_a_line_break()
    {
        var r = DeviceListParser.Parse("IP\tQeyd\n192.0.2.5\t\"a\nb\"\nbad\tx\n0.0.0.0\ty", new HashSet<string>());
        Assert.Single(r.Accepted);
        Assert.Equal([4, 5], r.Rejected.Select(x => x.Line));
    }
}
