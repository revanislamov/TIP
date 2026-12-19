using Tip.Core.Data;
using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Core.Monitoring;

public sealed record MonitorOptions
{
    public TimeSpan NormalInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan CableInterval { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan NormalTimeout { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan CableTimeout { get; init; } = TimeSpan.FromMilliseconds(800);
    public TimeSpan Tick { get; init; } = TimeSpan.FromMilliseconds(50);
    /// <summary>A longer pause between ticks means that the computer slept.</summary>
    public TimeSpan SleepGap { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan MacRefresh { get; init; } = TimeSpan.FromMinutes(5);
    public TimeSpan MacRetry { get; init; } = TimeSpan.FromSeconds(30);
    public int MaxConcurrency { get; init; } = 128;
}

public sealed record DeviceUpdate(long Id, DeviceStatus Status, int? Ms, DateTimeOffset OfflineSince, int?[] History);

/// <summary>
/// Pings all devices on a schedule. Drop and return events are raised one at a time on a background thread
/// and must return quickly. The UI collects results with <see cref="TakeUpdates"/> at its own pace.
/// </summary>
public sealed class MonitorService(IPinger pinger, INeighborResolver neighbors, ILocalNetwork network, MonitorOptions options) : IAsyncDisposable
{
    private sealed class Entry(Device device)
    {
        public readonly long Id = device.Id;
        public readonly string Ip = device.Ip;
        public readonly DeviceTracker Tracker = new();
        public DateTimeOffset Due, MacDue;
        public bool Busy, Dirty, WasOnLink, WasRouted, Cut;
    }

    private readonly Lock _lock = new();
    private readonly Dictionary<long, Entry> _entries = [];
    private readonly SemaphoreSlim _macSlots = new(8);
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;
    private int _active, _generation;
    private bool _cableMode;

    /// <summary>Device id, time of the first missed ping, time of detection.</summary>
    public event Action<long, DateTimeOffset, DateTimeOffset>? Dropped;
    /// <summary>Device id, time of the drop, time of return.</summary>
    public event Action<long, DateTimeOffset, DateTimeOffset>? Returned;
    public event Action<long, string>? MacLearned;

    /// <summary>This computer is no longer connected to the network of at least one device.</summary>
    public bool ConnectionLost { get { lock (_lock) return _entries.Values.Any(e => e.Cut); } }

    public bool CableMode
    {
        get { lock (_lock) return _cableMode; }
        set
        {
            lock (_lock)
            {
                if (_cableMode == value) return;
                _cableMode = value;
                Spread(_entries.Values, DateTimeOffset.UtcNow);
            }
        }
    }

    public void SetDevices(IEnumerable<Device> devices)
    {
        lock (_lock)
        {
            var wanted = devices.ToDictionary(d => d.Id);
            foreach (var e in _entries.Values.ToList())
                if (!wanted.TryGetValue(e.Id, out var d) || d.Ip != e.Ip) _entries.Remove(e.Id);
            var added = new List<Entry>();
            foreach (var d in wanted.Values)
            {
                if (_entries.ContainsKey(d.Id)) continue;
                var e = new Entry(d);
                _entries.Add(d.Id, e);
                added.Add(e);
            }
            Spread(added, DateTimeOffset.UtcNow);
        }
    }

    /// <summary>Pings every device now.</summary>
    public void PingNow() { lock (_lock) foreach (var e in _entries.Values) e.Due = default; }

    // Spreading the pings over the interval avoids a burst every few seconds.
    private void Spread(ICollection<Entry> entries, DateTimeOffset now)
    {
        var window = (_cableMode ? options.CableInterval : options.NormalInterval) * Math.Min(1, entries.Count / 50.0);
        var i = 0;
        foreach (var e in entries) e.Due = now + window * ((double)i++ / entries.Count);
    }

    public void Start() => _loop ??= Task.Run(() => LoopAsync(_stop.Token));

    public IReadOnlyList<DeviceUpdate> TakeUpdates()
    {
        lock (_lock)
        {
            var list = new List<DeviceUpdate>();
            foreach (var e in _entries.Values)
            {
                if (!e.Dirty) continue;
                e.Dirty = false;
                list.Add(new DeviceUpdate(e.Id, e.Tracker.Status, e.Tracker.LastMs, e.Tracker.OfflineSince, e.Tracker.History()));
            }
            return list;
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(options.Tick);
        var last = DateTimeOffset.UtcNow;
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                var now = DateTimeOffset.UtcNow;
                var due = new List<Entry>();
                TimeSpan timeout;
                int generation;
                lock (_lock)
                {
                    if (now - last > options.SleepGap)
                    {
                        _generation++; // ignore pings that were in flight during sleep
                        foreach (var e in _entries.Values) e.Tracker.ResetMisses();
                        Spread(_entries.Values, now);
                    }
                    else if (last - now > TimeSpan.FromSeconds(1)) // the clock was set back
                    {
                        foreach (var e in _entries.Values) e.MacDue = default;
                        Spread(_entries.Values, now);
                    }
                    last = now;
                    generation = _generation;
                    timeout = _cableMode ? options.CableTimeout : options.NormalTimeout;
                    var interval = _cableMode ? options.CableInterval : options.NormalInterval;
                    foreach (var e in _entries.Values.Where(e => !e.Busy && e.Due <= now).OrderBy(e => e.Due).Take(options.MaxConcurrency - _active).ToList())
                    {
                        e.Busy = true;
                        e.Due = e.Due + interval > now ? e.Due + interval : now + interval;
                        _active++;
                        due.Add(e);
                    }
                }
                foreach (var e in due) _ = ProbeAsync(e, timeout, generation, ct);
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>False when the device was deleted or got another address. Call under the lock.</summary>
    private bool IsCurrent(Entry e) => _entries.TryGetValue(e.Id, out var current) && current == e;

    private async Task ProbeAsync(Entry e, TimeSpan timeout, int generation, CancellationToken ct)
    {
        var learnMac = false;
        try
        {
            var sent = DateTimeOffset.UtcNow;
            var ms = await pinger.PingAsync(e.Ip, timeout, ct).ConfigureAwait(false);
            var (onLink, gateway) = (network.IsOnLink(e.Ip), network.HasGateway);
            lock (_lock)
            {
                if (ct.IsCancellationRequested || generation != _generation || !IsCurrent(e)) return;
                if (DateTimeOffset.UtcNow - sent > timeout + options.SleepGap) return; // the computer slept during this ping
                e.Cut = ms is null && !onLink && (e.WasOnLink || (e.WasRouted && !gateway));
                if (e.Cut) { e.Tracker.ResetMisses(); return; } // our own cable or Wi-Fi, not the device
                // The last answer tells how the device is reached now; a laptop can move to another network.
                if (ms is not null) (e.WasOnLink, e.WasRouted) = (onLink, !onLink && gateway);
                else e.WasOnLink |= onLink;
                var change = e.Tracker.Report(ms, sent);
                e.Dirty = true;
                var now = DateTimeOffset.UtcNow;
                if (change.Kind == ChangeKind.Returned) e.MacDue = default;
                if (ms is not null && onLink && e.MacDue <= now) { e.MacDue = now + options.MacRefresh; learnMac = true; }
                // Raised under the lock so that a drop and its return can never change places.
                if (change.Kind == ChangeKind.Dropped) Dropped?.Invoke(e.Id, change.DroppedAt, now);
                else if (change.Kind == ChangeKind.Returned) Returned?.Invoke(e.Id, change.DroppedAt, now);
            }
        }
        catch (OperationCanceledException) { }
        finally { lock (_lock) { e.Busy = false; _active--; } }

        if (!learnMac) return;
        try
        {
            await _macSlots.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var mac = await neighbors.ResolveAsync(e.Ip, ct).ConfigureAwait(false);
                lock (_lock)
                {
                    if (mac is null) e.MacDue = DateTimeOffset.UtcNow + options.MacRetry;
                    else if (!ct.IsCancellationRequested && IsCurrent(e)) MacLearned?.Invoke(e.Id, mac);
                }
            }
            finally { _macSlots.Release(); }
        }
        catch (OperationCanceledException) { }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_loop is not null) await _loop.ConfigureAwait(false);
    }
}
