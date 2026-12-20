using Microsoft.Data.Sqlite;

namespace Tip.Core.Data;

public sealed class DuplicateIpException(string ip) : Exception($"{ip} is already in the list.");
public sealed class NewerDataException() : Exception("The data was created by a newer version of TIP.");

/// <summary>Local SQLite storage. Safe to call from several threads.</summary>
public sealed class TipDatabase : IDisposable
{
    private const int SchemaVersion = 4;
    private const int ConstraintError = 19;
    private readonly Lock _lock = new();
    private readonly SqliteConnection _db;

    public TipDatabase(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        try
        {
            _db.Open();
            var version = Convert.ToInt32(Scalar("PRAGMA user_version"));
            if (version > SchemaVersion) throw new NewerDataException();
            Execute("PRAGMA journal_mode=WAL");
            Execute("PRAGMA synchronous=NORMAL");
            if (version < SchemaVersion)
            {
                if (version > 0)
                {
                    Execute("PRAGMA wal_checkpoint(TRUNCATE)");
                    File.Copy(path, $"{path}.v{version}.bak", true);
                }
                Migrate(version);
            }
            Execute("UPDATE events SET interrupted=1 WHERE returned_at IS NULL");
        }
        catch { _db.Dispose(); throw; }
    }

    public void Dispose() { lock (_lock) _db.Dispose(); }

    private void Migrate(int from)
    {
        using var tx = _db.BeginTransaction();
        if (from < 1)
            Execute("""
                CREATE TABLE devices(
                  id INTEGER PRIMARY KEY AUTOINCREMENT, ip TEXT NOT NULL UNIQUE, name TEXT NOT NULL, grp TEXT NOT NULL,
                  note TEXT NOT NULL, location TEXT NOT NULL, mac TEXT NOT NULL);
                CREATE TABLE events(
                  id INTEGER PRIMARY KEY AUTOINCREMENT, device_id INTEGER NOT NULL, ip TEXT NOT NULL, name TEXT NOT NULL,
                  dropped_at INTEGER NOT NULL, returned_at INTEGER, alert_id TEXT, interrupted INTEGER NOT NULL DEFAULT 0);
                CREATE INDEX events_dropped ON events(dropped_at);
                CREATE TABLE settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                """, tx);
        if (from < 2)
            Execute("""
                ALTER TABLE devices ADD COLUMN model TEXT NOT NULL DEFAULT '';
                ALTER TABLE devices ADD COLUMN kind TEXT NOT NULL DEFAULT '';
                """, tx);
        if (from < 3) Execute("ALTER TABLE devices ADD COLUMN ignored INTEGER NOT NULL DEFAULT 0", tx);
        if (from < 4)
            Execute("""
                ALTER TABLE devices ADD COLUMN parent INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE devices ADD COLUMN port TEXT NOT NULL DEFAULT '';
                CREATE TABLE hubs(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL UNIQUE, parent INTEGER NOT NULL DEFAULT 0, port TEXT NOT NULL DEFAULT '');
                """, tx);
        Execute($"PRAGMA user_version={SchemaVersion}", tx);
        tx.Commit();
    }

    private SqliteCommand Command(string sql, SqliteTransaction? tx, (string Name, object? Value)[] args)
    {
        var c = _db.CreateCommand();
        c.CommandText = sql;
        c.Transaction = tx;
        foreach (var (name, value) in args) c.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return c;
    }

    private void Execute(string sql, SqliteTransaction? tx = null, params (string, object?)[] args)
    {
        using var c = Command(sql, tx, args);
        c.ExecuteNonQuery();
    }

    private object? Scalar(string sql, SqliteTransaction? tx = null, params (string, object?)[] args)
    {
        using var c = Command(sql, tx, args);
        return c.ExecuteScalar();
    }

    public IReadOnlyList<Device> GetDevices()
    {
        lock (_lock)
        {
            using var c = Command("SELECT id,ip,name,grp,note,location,mac,model,kind,ignored,parent,port FROM devices ORDER BY id", null, []);
            using var r = c.ExecuteReader();
            var list = new List<Device>();
            while (r.Read())
                list.Add(new Device
                {
                    Id = r.GetInt64(0), Ip = r.GetString(1), Name = r.GetString(2), Group = r.GetString(3),
                    Note = r.GetString(4), Location = r.GetString(5), Mac = r.GetString(6),
                    Model = r.GetString(7), Kind = Enum.TryParse<DeviceKind>(r.GetString(8), out var kind) ? kind : DeviceKind.Unknown,
                    Ignored = r.GetInt64(9) != 0, Parent = r.GetInt64(10), Port = r.GetString(11),
                });
            return list;
        }
    }

    private static (string, object?)[] Args(Device d) =>
        [("$id", d.Id), ("$ip", d.Ip), ("$name", d.Name), ("$grp", d.Group), ("$note", d.Note), ("$loc", d.Location), ("$mac", d.Mac), ("$model", d.Model), ("$kind", d.Kind == DeviceKind.Unknown ? "" : d.Kind.ToString()), ("$ignored", d.Ignored ? 1 : 0), ("$parent", d.Parent), ("$port", d.Port)];

    private Device Insert(Device d, SqliteTransaction? tx) => d with
    {
        Id = (long)Scalar("INSERT INTO devices(ip,name,grp,note,location,mac,model,kind,ignored,parent,port) VALUES($ip,$name,$grp,$note,$loc,$mac,$model,$kind,$ignored,$parent,$port) RETURNING id", tx, Args(d)[1..])!,
    };

    private void Update(Device d, SqliteTransaction? tx) =>
        Execute("UPDATE devices SET ip=$ip,name=$name,grp=$grp,note=$note,location=$loc,mac=$mac,model=$model,kind=$kind,ignored=$ignored,parent=$parent,port=$port WHERE id=$id", tx, Args(d));

    public Device AddDevice(Device d)
    {
        lock (_lock)
            try { return Insert(d, null); }
            catch (SqliteException e) when (e.SqliteErrorCode == ConstraintError) { throw new DuplicateIpException(d.Ip); }
    }

    public void UpdateDevice(Device d)
    {
        lock (_lock)
            try { Update(d, null); }
            catch (SqliteException e) when (e.SqliteErrorCode == ConstraintError) { throw new DuplicateIpException(d.Ip); }
    }

    public void DeleteDevices(IEnumerable<long> ids)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            foreach (var id in ids) { Execute("DELETE FROM devices WHERE id=$id", tx, ("$id", id)); Detach(id, tx); }
            tx.Commit();
        }
    }

    /// <summary>What was connected to a deleted node is connected to nothing.</summary>
    private void Detach(long id, SqliteTransaction? tx)
    {
        Execute("UPDATE devices SET parent=0,port='' WHERE parent=$id", tx, ("$id", id));
        Execute("UPDATE hubs SET parent=0,port='' WHERE parent=$id", tx, ("$id", id));
    }

    public IReadOnlyList<Hub> GetHubs()
    {
        lock (_lock)
        {
            using var c = Command("SELECT id,name,parent,port FROM hubs ORDER BY id", null, []);
            using var r = c.ExecuteReader();
            var list = new List<Hub>();
            while (r.Read()) list.Add(new Hub(-r.GetInt64(0), r.GetString(1), r.GetInt64(2), r.GetString(3)));
            return list;
        }
    }

    /// <summary>Adds a switch without an address. An existing one with this name is returned.</summary>
    public Hub AddHub(string name) { lock (_lock) return AddHub(name, null); }

    private Hub AddHub(string name, SqliteTransaction? tx)
    {
        Execute("INSERT OR IGNORE INTO hubs(name) VALUES($n)", tx, ("$n", name));
        var id = (long)Scalar("SELECT id FROM hubs WHERE name=$n", tx, ("$n", name))!;
        return new Hub(-id, name, (long)Scalar("SELECT parent FROM hubs WHERE id=$id", tx, ("$id", id))!, (string)Scalar("SELECT port FROM hubs WHERE id=$id", tx, ("$id", id))!);
    }

    /// <returns>False when another one has this name.</returns>
    public bool UpdateHub(Hub h)
    {
        lock (_lock)
            try { Execute("UPDATE hubs SET name=$n,parent=$p,port=$port WHERE id=$id", null, ("$n", h.Name), ("$p", h.Parent), ("$port", h.Port), ("$id", -h.Id)); return true; }
            catch (SqliteException e) when (e.SqliteErrorCode == ConstraintError) { return false; }
    }

    public void DeleteHub(long id)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            Execute("DELETE FROM hubs WHERE id=$id", tx, ("$id", -id));
            Detach(id, tx);
            tx.Commit();
        }
    }

    /// <summary>A cable in a backup. Nodes are named by IP address, or by name after "hub:".</summary>
    public sealed record Link(string Node, string Parent, string Port);
    public const string HubPrefix = "hub:";

    private long Resolve(string node, SqliteTransaction tx) =>
        node.StartsWith(HubPrefix, StringComparison.Ordinal) ? AddHub(node[HubPrefix.Length..], tx).Id
        : node.Length > 0 && Scalar("SELECT id FROM devices WHERE ip=$ip", tx, ("$ip", node)) is long id ? id : 0;

    /// <summary>Adds new addresses and updates existing ones, which keep their cable unless a link names another. All or nothing; nothing is deleted.</summary>
    public void Merge(IEnumerable<Device> devices, IEnumerable<KeyValuePair<string, string>> settings, IEnumerable<Link>? links = null)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            foreach (var d in devices)
                if (Scalar("SELECT id FROM devices WHERE ip=$ip", tx, ("$ip", d.Ip)) is long id)
                    Update(d with { Id = id, Parent = (long)Scalar("SELECT parent FROM devices WHERE id=$id", tx, ("$id", id))!, Port = (string)Scalar("SELECT port FROM devices WHERE id=$id", tx, ("$id", id))! }, tx);
                else Insert(d, tx);
            foreach (var l in links ?? [])
            {
                var (node, parent) = (Resolve(l.Node, tx), Resolve(l.Parent, tx));
                if (node != 0) Execute($"UPDATE {(node < 0 ? "hubs" : "devices")} SET parent=$p,port=$port WHERE id=$id", tx, ("$p", parent), ("$port", l.Port), ("$id", Math.Abs(node)));
            }
            foreach (var (key, value) in settings) SetSetting(key, value, tx);
            tx.Commit();
        }
    }

    public long AddDrop(Device d, DateTimeOffset at, string? alertId)
    {
        lock (_lock)
            return (long)Scalar("INSERT INTO events(device_id,ip,name,dropped_at,alert_id) VALUES($d,$ip,$name,$at,$a) RETURNING id", null,
                ("$d", d.Id), ("$ip", d.Ip), ("$name", d.Name), ("$at", at.ToUnixTimeMilliseconds()), ("$a", alertId))!;
    }

    public void CloseDrop(long eventId, DateTimeOffset at)
    {
        lock (_lock) Execute("UPDATE events SET returned_at=$at WHERE id=$id", null, ("$at", at.ToUnixTimeMilliseconds()), ("$id", eventId));
    }

    /// <summary>Marks an outage whose end will never be known, because its device was deleted or got another address.</summary>
    public void InterruptDrop(long eventId)
    {
        lock (_lock) Execute("UPDATE events SET interrupted=1 WHERE id=$id AND returned_at IS NULL", null, ("$id", eventId));
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<OutageEvent> GetEvents(int limit)
    {
        lock (_lock)
        {
            using var c = Command("SELECT id,device_id,ip,name,dropped_at,returned_at,alert_id,interrupted FROM events ORDER BY dropped_at DESC,id DESC LIMIT $n", null, [("$n", limit)]);
            using var r = c.ExecuteReader();
            var list = new List<OutageEvent>();
            while (r.Read())
                list.Add(new OutageEvent
                {
                    Id = r.GetInt64(0), DeviceId = r.GetInt64(1), Ip = r.GetString(2), Name = r.GetString(3),
                    DroppedAt = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(4)),
                    ReturnedAt = r.IsDBNull(5) ? null : DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(5)),
                    AlertId = r.IsDBNull(6) ? null : r.GetString(6), Interrupted = r.GetInt64(7) != 0,
                });
            return list;
        }
    }

    public void ClearEvents() { lock (_lock) Execute("DELETE FROM events"); }

    public string? GetSetting(string key)
    {
        lock (_lock) return Scalar("SELECT value FROM settings WHERE key=$k", null, ("$k", key)) as string;
    }

    public IReadOnlyDictionary<string, string> GetSettings()
    {
        lock (_lock)
        {
            using var c = Command("SELECT key,value FROM settings", null, []);
            using var r = c.ExecuteReader();
            var d = new Dictionary<string, string>();
            while (r.Read()) d[r.GetString(0)] = r.GetString(1);
            return d;
        }
    }

    public void SetSetting(string key, string value) { lock (_lock) SetSetting(key, value, null); }

    private void SetSetting(string key, string value, SqliteTransaction? tx) =>
        Execute("INSERT INTO settings VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=$v", tx, ("$k", key), ("$v", value));
}
