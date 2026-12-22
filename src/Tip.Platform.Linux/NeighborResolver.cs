using System.Net;
using System.Net.Sockets;
using Tip.Core.Mac;
using Tip.Core.Platform;

namespace Tip.Platform.Linux;

/// <summary>
/// Reads the kernel's neighbour table. When the address is not in it, a UDP packet makes the kernel ask by ARP;
/// a device that blocks ping and the port still answers ARP.
/// </summary>
public sealed class NeighborResolver : INeighborResolver
{
    private const string Table = "/proc/net/arp";

    public async Task<string?> ResolveAsync(string ip, CancellationToken ct)
    {
        if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != AddressFamily.InterNetwork) return null;
        if (Read(ip) is { } known) return known;
        try
        {
            using var udp = new UdpClient(AddressFamily.InterNetwork);
            await udp.SendAsync(new byte[1], new IPEndPoint(address, 9), ct).ConfigureAwait(false); // discard port
        }
        catch (SocketException) { return null; } // no route: not on the local network
        // The kernel tries three times, one second apart.
        for (var i = 0; i < 15; i++)
        {
            await Task.Delay(200, ct).ConfigureAwait(false);
            if (Read(ip) is { } mac) return mac;
        }
        return null;
    }

    private static string? Read(string ip)
    {
        try { return Find(File.ReadAllText(Table), ip); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>
    /// The MAC address of the IP address in the text of /proc/net/arp. Entries with flags 0x0 are incomplete:
    /// the kernel asked and nobody answered.
    /// </summary>
    internal static string? Find(string table, string ip)
    {
        foreach (var line in table.Split('\n').Skip(1))
        {
            // IP address, HW type, Flags, HW address, Mask, Device
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 4 || f[0] != ip) continue;
            if (!int.TryParse(f[2].AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out var flags) || (flags & 0x2) == 0) continue;
            var mac = MacAddress.Format(f[3]);
            if (mac.Length > 0 && mac != "00:00:00:00:00:00") return mac;
        }
        return null;
    }
}
