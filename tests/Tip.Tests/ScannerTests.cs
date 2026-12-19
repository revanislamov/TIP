using System.Collections.Concurrent;
using Tip.Core.Net;
using Tip.Core.Platform;
using Tip.Core.Scanning;

namespace Tip.Tests;

public class ScannerTests
{
    /// <summary>Address .1 answers everything, .2 blocks ping, .3 answers ARP only the second time, .4 does not exist.</summary>
    private sealed class FakeLan(bool onLink) : IPinger, INeighborResolver, ILocalNetwork
    {
        public readonly ConcurrentDictionary<string, string> Calls = new();
        public string? PrimaryAddress => null;
        public bool IsOnLink(string ip) => onLink;
        public IReadOnlyList<NetworkChoice> Networks => [];
        public bool HasGateway => true;

        public Task<int?> PingAsync(string ip, TimeSpan timeout, CancellationToken ct)
        {
            Calls.AddOrUpdate(ip, "P", (_, v) => v + "P");
            return Task.FromResult<int?>(ip is "192.0.2.1" or "192.0.2.3" ? 5 : null);
        }

        public Task<string?> ResolveAsync(string ip, CancellationToken ct)
        {
            var calls = Calls.AddOrUpdate(ip, "A", (_, v) => v + "A");
            return Task.FromResult(ip is "192.0.2.1" or "192.0.2.2" || ip == "192.0.2.3" && calls.Count(c => c == 'A') == 2 ? "00:11:22:00:00:01" : null);
        }
    }

    private static async Task<(FakeLan Lan, List<ScanHit> Hits, int Done)> Scan(bool onLink)
    {
        var lan = new FakeLan(onLink);
        var hits = new ConcurrentBag<ScanHit>();
        var done = 0;
        Assert.True(IpRange.TryParse("192.0.2.1-4", null, out var range, out _));
        await new NetworkScanner(lan, lan, lan).ScanAsync(range!, hits.Add, _ => Interlocked.Increment(ref done), TestContext.Current.CancellationToken);
        return (lan, [.. hits.OrderBy(h => h.Ip)], done);
    }

    [Fact]
    public async Task Local_scan_resolves_the_mac_before_it_pings()
    {
        var (lan, hits, done) = await Scan(true);
        Assert.Equal("AP", lan.Calls["192.0.2.1"]);
        Assert.Equal("APA", lan.Calls["192.0.2.3"]);
        Assert.Equal(["192.0.2.1", "192.0.2.2", "192.0.2.3"], hits.Select(h => h.Ip));
        Assert.All(hits, h => Assert.Equal("00:11:22:00:00:01", h.Mac));
        Assert.Null(hits[1].Ms);
        Assert.Equal(4, done);
    }

    [Fact]
    public async Task Remote_scan_uses_only_ping()
    {
        var (lan, hits, _) = await Scan(false);
        Assert.Equal("PP", lan.Calls["192.0.2.4"]);
        Assert.Equal(["192.0.2.1", "192.0.2.3"], hits.Select(h => h.Ip));
        Assert.All(hits, h => Assert.Null(h.Mac));
    }
}
