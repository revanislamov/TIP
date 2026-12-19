using System.Net;
using System.Net.Sockets;
using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Core.Scanning;

public sealed record ScanHit(string Ip, int? Ms, string? Mac, string HostName);

public sealed class NetworkScanner(IPinger pinger, INeighborResolver neighbors, ILocalNetwork network)
{
    private const int MaxConcurrency = 128;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    /// <summary>Reports each device as it is found. Callbacks come from background threads.</summary>
    public async Task ScanAsync(IpRange range, Action<ScanHit> found, Action<int> done, CancellationToken ct)
    {
        var finished = 0;
        var limits = new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrency, CancellationToken = ct };
        await Parallel.ForEachAsync(range.Addresses, limits, async (address, token) =>
        {
            var ip = Ipv4.Format(address);
            // ARP goes first: Windows often fails to resolve an address that was just pinged during a scan.
            // It also finds devices whose firewall blocks ping, but only on the local network.
            var onLink = network.IsOnLink(ip);
            var mac = onLink ? await neighbors.ResolveAsync(ip, token).ConfigureAwait(false) : null;
            var ms = await pinger.PingAsync(ip, Timeout, token).ConfigureAwait(false);
            if (ms is null && (mac is not null || !onLink)) ms = await pinger.PingAsync(ip, Timeout, token).ConfigureAwait(false);
            if (onLink && ms is not null) mac ??= await neighbors.ResolveAsync(ip, token).ConfigureAwait(false);
            if (ms is not null || mac is not null) found(new ScanHit(ip, ms, mac, await HostNameAsync(ip, token).ConfigureAwait(false)));
            done(Interlocked.Increment(ref finished));
        }).ConfigureAwait(false);
    }

    private static async Task<string> HostNameAsync(string ip, CancellationToken ct)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(ip, ct).WaitAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
            return entry.HostName == ip ? "" : entry.HostName;
        }
        catch (Exception e) when (e is SocketException or TimeoutException or ArgumentException) { return ""; }
    }
}
