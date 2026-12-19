using System.Net;
using System.Net.NetworkInformation;

namespace Tip.Core.Net;

public interface IPinger
{
    /// <summary>Round trip in milliseconds, or null when there was no answer.</summary>
    Task<int?> PingAsync(string ip, TimeSpan timeout, CancellationToken ct);
}

public sealed class SystemPinger : IPinger
{
    public async Task<int?> PingAsync(string ip, TimeSpan timeout, CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(IPAddress.Parse(ip), timeout, cancellationToken: ct).ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? (int)reply.RoundtripTime : null;
        }
        catch (Exception e) when (e is PingException or ArgumentException) { return null; } // for example, no network adapter
    }
}
