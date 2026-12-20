using System.Collections.Concurrent;
using System.Threading.Channels;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;
using Tip.Core.Monitoring;
using Tip.Core.Net;
using Tip.Core.Platform;
using Tip.Core.Scanning;

namespace Tip.App.Services;

public sealed record PlatformServices(
    INeighborResolver Neighbors, IAlertSound Sound, IAutostart Autostart, ITerminalLauncher Terminal,
    IRemoteAccess Remote, INmapLocator Nmap, IPrivilegeChecker Privileges, IMotionPreference Motion,
    IWinBox? WinBox = null);

/// <summary>Owns the data and the background work. Has no user interface code.</summary>
public sealed class TipSession : IAsyncDisposable
{
    private readonly ConcurrentDictionary<long, Device> _devices = new();
    private readonly Dictionary<long, Hub> _hubs = []; // used on the UI thread only
    private readonly ConcurrentDictionary<long, long> _openEvents = new();
    private readonly Channel<Action> _writes = Channel.CreateUnbounded<Action>(new() { SingleReader = true });
    private readonly Task _writer;
    private int _historyVersion;

    public TipSession(string dataFolder, PlatformServices platform, IPinger? pinger = null, ILocalNetwork? network = null, MonitorOptions? options = null, IDeviceIdentifier? identifier = null)
    {
        Folder = dataFolder;
        Platform = platform;
        Network = network ?? new LocalNetwork();
        pinger ??= new SystemPinger();
        Db = new TipDatabase(Path.Combine(dataFolder, "tip.db"));
        foreach (var d in Db.GetDevices()) _devices[d.Id] = d;
        RefineKinds();
        foreach (var h in Db.GetHubs()) _hubs[h.Id] = h;
        Monitor = new MonitorService(pinger, platform.Neighbors, Network, options ?? new MonitorOptions());
        Scanner = new NetworkScanner(pinger, platform.Neighbors, Network);
        Identifier = identifier ?? new DeviceIdentifier(Network);
        ReloadVendors();

        Monitor.Dropped += OnDropped;
        Monitor.Returned += OnReturned;
        Monitor.MacLearned += (id, mac) => { if (_devices.TryGetValue(id, out var d) && d.Mac != mac) MacUpdates.Enqueue((id, mac)); };
        _writer = Task.Run(async () =>
        {
            await foreach (var write in _writes.Reader.ReadAllAsync())
                try { write(); } catch (Exception e) { Log(e); }
        });
        Monitor.SetDevices(_devices.Values);
    }

    public string Folder { get; }
    public PlatformServices Platform { get; }
    public ILocalNetwork Network { get; }
    public TipDatabase Db { get; }
    public MonitorService Monitor { get; }
    public NetworkScanner Scanner { get; }
    public IDeviceIdentifier Identifier { get; }
    public CableWatcher Watcher { get; } = new();
    public VendorDatabase Vendors { get; private set; } = VendorDatabase.Empty;

    /// <summary>Filled by background threads, emptied by the UI.</summary>
    public ConcurrentQueue<(long Id, string Mac)> MacUpdates { get; } = new();
    /// <summary>Changes whenever the event history changes.</summary>
    public int HistoryVersion => Volatile.Read(ref _historyVersion);
    /// <summary>Monitored devices that dropped and have not returned, without the ignored ones.</summary>
    public int OngoingOutages => _openEvents.Count(e => !(_devices.TryGetValue(e.Key, out var d) && d.Ignored));

    public string VendorPath => Path.Combine(Folder, VendorFile.FileName);

    /// <summary>The copy made by the installer and the one downloaded by the app; the newer one is used.</summary>
    public void ReloadVendors() =>
        Vendors = VendorDatabase.LoadFirst(new[] { VendorPath, Path.Combine(AppContext.BaseDirectory, "data", VendorFile.FileName) }
            .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc));

    private void OnDropped(long id, DateTimeOffset droppedAt, DateTimeOffset now)
    {
        if (!_devices.TryGetValue(id, out var device)) return;
        var alert = Monitor.CableMode && !device.Ignored ? Watcher.Dropped(id, droppedAt, now) : null;
        _openEvents[id] = 0;
        _writes.Writer.TryWrite(() =>
        {
            _openEvents.TryUpdate(id, Db.AddDrop(device, droppedAt, alert), 0);
            Interlocked.Increment(ref _historyVersion);
        });
    }

    private void OnReturned(long id, DateTimeOffset droppedAt, DateTimeOffset now)
    {
        Watcher.Returned(id, now);
        _writes.Writer.TryWrite(() =>
        {
            if (_openEvents.TryRemove(id, out var row) && row > 0) Db.CloseDrop(row, now);
            Interlocked.Increment(ref _historyVersion);
        });
    }

    public IReadOnlyList<Device> Devices => [.. _devices.Values.OrderBy(d => d.Id)];

    public Device? Find(long id) => _devices.GetValueOrDefault(id);

    public Device Add(Device d)
    {
        d = Db.AddDevice(d);
        _devices[d.Id] = d;
        Monitor.SetDevices(_devices.Values);
        return d;
    }

    public void AddMany(IEnumerable<Device> devices)
    {
        Db.Merge(devices, []);
        Reload();
    }

    public void Update(Device d)
    {
        Db.UpdateDevice(d);
        var ipChanged = _devices.TryGetValue(d.Id, out var old) && old.Ip != d.Ip;
        Keep(d);
        if (!ipChanged) return;
        Forget(d.Id);
        Monitor.SetDevices(_devices.Values);
    }

    public void Delete(IReadOnlyCollection<long> ids)
    {
        Db.DeleteDevices(ids);
        foreach (var id in ids) { _devices.TryRemove(id, out _); Detach(id); }
        Monitor.SetDevices(_devices.Values);
        foreach (var id in ids) Forget(id);
    }

    private void Forget(long id)
    {
        Watcher.Forget(id);
        _writes.Writer.TryWrite(() =>
        {
            if (!_openEvents.TryRemove(id, out var row)) return;
            if (row > 0) Db.InterruptDrop(row);
            Interlocked.Increment(ref _historyVersion);
        });
    }

    /// <summary>Reads the devices again after an import.</summary>
    public void Reload()
    {
        foreach (var d in Db.GetDevices()) Keep(d);
        _hubs.Clear();
        foreach (var h in Db.GetHubs()) _hubs[h.Id] = h;
        Monitor.SetDevices(_devices.Values);
    }

    /// <summary>Switches without an IP address.</summary>
    public IReadOnlyCollection<Hub> Hubs => _hubs.Values;
    public Hub? FindHub(long id) => _hubs.GetValueOrDefault(id);
    public Hub AddHub(string name) { var h = Db.AddHub(name); return _hubs[h.Id] = h; }

    /// <returns>False when another switch has this name.</returns>
    public bool UpdateHub(Hub h)
    {
        if (!Db.UpdateHub(h)) return false;
        _hubs[h.Id] = h;
        return true;
    }

    public void DeleteHub(long id)
    {
        Db.DeleteHub(id);
        _hubs.Remove(id);
        Detach(id);
    }

    /// <summary>The same as the database does when a node is deleted.</summary>
    private void Detach(long id)
    {
        foreach (var d in _devices.Values) if (d.Parent == id) _devices[d.Id] = d with { Parent = 0, Port = "" };
        foreach (var h in _hubs.Values.ToList()) if (h.Parent == id) _hubs[h.Id] = h with { Parent = 0, Port = "" };
    }

    /// <summary>Version 1.5 tells face terminals from card readers and DVR from NVR. Devices that are already in the list are corrected once.</summary>
    private void RefineKinds()
    {
        if (Db.GetSetting("kinds") is not null) return;
        foreach (var d in _devices.Values)
            if (d.Kind is DeviceKind.AccessControl or DeviceKind.Recorder or DeviceKind.Camera && Models.Find(d.Model, d.Model.Split(' ')[0]) is { } found && found.Kind != d.Kind)
                Db.UpdateDevice(_devices[d.Id] = d with { Kind = found.Kind });
        Db.SetSetting("kinds", "2");
    }

    private void Keep(Device d)
    {
        _devices[d.Id] = d;
        if (d.Ignored) Watcher.Forget(d.Id); // takes it out of an alert that is open now
    }

    public void Log(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Folder, "error.log"), $"{DateTime.Now:O} {e}{Environment.NewLine}"); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }

    public async ValueTask DisposeAsync()
    {
        await Monitor.DisposeAsync().ConfigureAwait(false);
        _writes.Writer.TryComplete();
        await _writer.ConfigureAwait(false);
        Db.Dispose();
        (Network as IDisposable)?.Dispose();
    }
}
