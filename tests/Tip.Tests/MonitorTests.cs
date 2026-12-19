using System.Collections.Concurrent;
using Tip.Core.Data;
using Tip.Core.Monitoring;
using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Tests;

public class MonitorTests
{
    private sealed class FakePinger : IPinger
    {
        public readonly ConcurrentDictionary<string, bool> Down = new();
        public int Active, Peak, Total;
        public int DelayMs;
        public async Task<int?> PingAsync(string ip, TimeSpan timeout, CancellationToken ct)
        {
            Interlocked.Increment(ref Total);
            var n = Interlocked.Increment(ref Active);
            int p; while (n > (p = Peak) && Interlocked.CompareExchange(ref Peak, n, p) != p) { }
            try { await Task.Delay(DelayMs, ct); return Down.ContainsKey(ip) ? null : 1; }
            finally { Interlocked.Decrement(ref Active); }
        }
    }

    private sealed class FakeNetwork : ILocalNetwork
    {
        public volatile bool Up = true;
        public IReadOnlyList<NetworkChoice> Networks => [];
        public bool HasGateway => Up;
        public volatile string? OffLink;
        public bool IsOnLink(string ip) => Up && ip != OffLink;
        public string? PrimaryAddress => null;
    }

    private sealed class FakeNeighbors : INeighborResolver
    {
        public Task<string?> ResolveAsync(string ip, CancellationToken ct) => Task.FromResult<string?>("001122334455");
    }

    private static MonitorOptions Fast => new() { NormalInterval = TimeSpan.FromMilliseconds(60), CableInterval = TimeSpan.FromMilliseconds(30), Tick = TimeSpan.FromMilliseconds(10) };

    private static async Task Until(Func<bool> ok)
    {
        for (var i = 0; i < 500; i++) { if (ok()) return; await Task.Delay(10, TestContext.Current.CancellationToken); }
        Assert.Fail("The expected state was not reached.");
    }

    [Fact]
    public async Task Reports_drop_return_and_mac()
    {
        var ping = new FakePinger();
        await using var m = new MonitorService(ping, new FakeNeighbors(), new FakeNetwork(), Fast);
        var log = new ConcurrentQueue<string>();
        m.Dropped += (id, _, _) => log.Enqueue($"drop {id}");
        m.Returned += (id, _, _) => log.Enqueue($"back {id}");
        m.MacLearned += (id, mac) => log.Enqueue($"mac {id} {mac}");
        m.SetDevices([new Device { Id = 1, Ip = "192.0.2.1" }]);
        m.Start();
        await Until(() => log.Contains("mac 1 001122334455"));
        ping.Down["192.0.2.1"] = true;
        await Until(() => log.Contains("drop 1"));
        ping.Down.Clear();
        await Until(() => log.Contains("back 1"));
        Assert.Contains(m.TakeUpdates(), u => u.Id == 1 && u.Status == DeviceStatus.Online);
    }

    [Fact]
    public async Task Losing_our_own_network_is_not_a_drop()
    {
        var ping = new FakePinger(); var net = new FakeNetwork();
        await using var m = new MonitorService(ping, new FakeNeighbors(), net, Fast);
        var drops = 0;
        m.Dropped += (_, _, _) => Interlocked.Increment(ref drops);
        m.SetDevices([new Device { Id = 1, Ip = "192.0.2.1" }, new Device { Id = 2, Ip = "192.0.2.2" }]);
        m.Start();
        await Until(() => m.TakeUpdates().Any(u => u.Status == DeviceStatus.Online));
        net.Up = false; ping.Down["192.0.2.1"] = true; ping.Down["192.0.2.2"] = true;
        await Until(() => m.ConnectionLost);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(0, drops);
        net.Up = true; ping.Down.Clear();
        await Until(() => !m.ConnectionLost);
    }

    [Fact]
    public async Task Limits_concurrency_and_never_overlaps_a_device()
    {
        var ping = new FakePinger { DelayMs = 100 };
        await using var m = new MonitorService(ping, new FakeNeighbors(), new FakeNetwork(), Fast with { MaxConcurrency = 16 });
        m.SetDevices(Enumerable.Range(1, 200).Select(i => new Device { Id = i, Ip = $"192.0.2.{i}" }));
        m.Start();
        await Until(() => ping.Total > 60);
        Assert.InRange(ping.Peak, 2, 16);
        m.SetDevices([new Device { Id = 1, Ip = "192.0.2.1" }]);
        await Task.Delay(400, TestContext.Current.CancellationToken);
        ping.Peak = 0;
        await Task.Delay(400, TestContext.Current.CancellationToken);
        Assert.Equal(1, ping.Peak);
    }

    [Fact]
    public async Task Drop_is_reported_after_moving_to_another_network()
    {
        var (ping, net) = (new FakePinger(), new FakeNetwork());
        await using var m = new MonitorService(ping, new FakeNeighbors(), net, Fast);
        var drops = 0;
        m.Dropped += (_, _, _) => Interlocked.Increment(ref drops);
        m.SetDevices([new Device { Id = 7, Ip = "192.0.2.7" }]);
        m.Start();
        await Until(() => m.TakeUpdates().Any(u => u.Status == DeviceStatus.Online));
        net.OffLink = "192.0.2.7"; // still answers, but through a router
        var seen = ping.Total;
        await Until(() => ping.Total > seen + 2);
        ping.Down["192.0.2.7"] = true;
        await Until(() => drops == 1);
    }

    [Fact]
    public async Task Own_cable_cut_does_not_drop_devices_behind_a_router()
    {
        var ping = new FakePinger();
        var net = new FakeNetwork { OffLink = "192.0.2.7" };
        await using var m = new MonitorService(ping, new FakeNeighbors(), net, Fast);
        var drops = 0;
        m.Dropped += (_, _, _) => Interlocked.Increment(ref drops);
        m.SetDevices([new Device { Id = 7, Ip = "192.0.2.7" }]);
        m.Start();
        await Until(() => m.TakeUpdates().Any(u => u.Status == DeviceStatus.Online));
        (net.Up, ping.Down["192.0.2.7"]) = (false, true);
        await Until(() => m.ConnectionLost);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(0, drops);
        net.Up = true; // the connection is back, the device is really gone
        await Until(() => drops == 1);
        Assert.False(m.ConnectionLost);
    }
}
