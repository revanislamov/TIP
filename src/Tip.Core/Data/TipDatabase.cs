using Microsoft.Data.Sqlite;

namespace Tip.Core.Data;

public sealed class DuplicateIpException(string ip) : Exception($"{ip} is already in the list.");
public sealed class NewerDataException() : Exception("The data was created by a newer version of TIP.");

/// <summary>Local SQLite storage. Safe to call from several threads.</summary>
public sealed class TipDatabase : IDisposable
{
    private const int SchemaVersion = 3;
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
            using var c = Command("SELECT id,ip,name,grp,note,location,mac,model,kind,ignored FROM devices ORDER BY id", null, []);
            using var r = c.ExecuteReader();
            var list = new List<Device>();
            while (r.Read())
                list.Add(new Device
                {
                    Id = r.GetInt64(0), Ip = r.GetString(1), Name = r.GetString(2), Group = r.GetString(3),
                    Note = r.GetString(4), Location = r.GetString(5), Mac = r.GetString(6),
                    Model = r.GetString(7), Kind = Enum.TryParse<DeviceKind>(r.GetString(8), out var kind) ? kind : DeviceKind.Unknown,
                    Ignored = r.GetInt64(9) != 0,
                });
            return list;
        }
    }

    private static (string, object?)[] Args(Device d) =>
        [("$id", d.Id), ("$ip", d.Ip), ("$name", d.Name), ("$grp", d.Group), ("$note", d.Note), ("$loc", d.Location), ("$mac", d.Mac), ("$model", d.Model), ("$kind", d.Kind == DeviceKind.Unknown ? "" : d.Kind.ToString()), ("$ignored", d.Ignored ? 1 : 0)];

    private Device Insert(Device d, SqliteTransaction? tx) => d with
    {
        Id = (long)Scalar("INSERT INTO devices(ip,name,grp,note,location,mac,model,kind,ignored) VALUES($ip,$name,$grp,$note,$loc,$mac,$model,$kind,$ignored) RETURNING id", tx, Args(d)[1..])!,
    };

    private void Update(Device d, SqliteTransaction? tx) =>
        Execute("UPDATE devices SET ip=$ip,name=$name,grp=$grp,note=$note,location=$loc,mac=$mac,model=$model,kind=$kind,ignored=$ignored WHERE id=$id", tx, Args(d));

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
            foreach (var id in ids) Execute("DELETE FROM devices WHERE id=$id", tx, ("$id", id));
            tx.Commit();
        }
    }

    /// <summary>Adds new addresses and updates existing ones. All or nothing; nothing is deleted.</summary>
    public void Merge(IEnumerable<Device> devices, IEnumerable<KeyValuePair<string, string>> settings)
    {
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            foreach (var d in devices)
                if (Scalar("SELECT id FROM devices WHERE ip=$ip", tx, ("$ip", d.Ip)) is long id) Update(d with { Id = id }, tx);
                else Insert(d, tx);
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
