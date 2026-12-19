using System.Globalization;

namespace Tip.Core.Net;

public enum RangeError { None, Empty, Invalid, Reversed, TooLarge }

/// <summary>A sorted set of IPv4 addresses parsed from user input.</summary>
public sealed class IpRange
{
    public const int MaxAddresses = 65_536;

    private IpRange(List<uint> addresses) => Addresses = addresses;

    public IReadOnlyList<uint> Addresses { get; }

    /// <param name="text">Addresses, "a.b.c.1-254", "a.b.c.1-a.b.c.9" or CIDR, separated by commas, semicolons or lines.</param>
    /// <param name="localAddress">Supplies the network part for the short form "1-254".</param>
    public static bool TryParse(string? text, string? localAddress, out IpRange? range, out RangeError error)
    {
        range = null;
        var parts = (text ?? "").Split([',', ';', '\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) { error = RangeError.Empty; return false; }

        var all = new SortedSet<uint>();
        foreach (var part in parts)
        {
            error = ParsePart(part, localAddress, out var first, out var last);
            if (error != RangeError.None) return false;
            if ((ulong)last - first + 1 > MaxAddresses) { error = RangeError.TooLarge; return false; }
            if (!Ipv4.IsHost(first) || !Ipv4.IsHost(last)) { error = RangeError.Invalid; return false; }
            for (ulong a = first; a <= last; a++) all.Add((uint)a);
            if (all.Count > MaxAddresses) { error = RangeError.TooLarge; return false; }
        }
        range = new IpRange([.. all]);
        error = RangeError.None;
        return true;
    }

    private static RangeError ParsePart(string part, string? local, out uint first, out uint last)
    {
        first = last = 0;
        var slash = part.IndexOf('/');
        if (slash >= 0)
        {
            if (!Ipv4.TryParse(part[..slash].Trim(), out var ip)
                || !int.TryParse(part[(slash + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var bits)
                || bits > 32) return RangeError.Invalid;
            var mask = bits == 0 ? 0 : uint.MaxValue << (32 - bits);
            first = ip & mask;
            last = first | ~mask;
            if (bits <= 30) { first++; last--; } // skip the network and broadcast addresses
            return RangeError.None;
        }

        var dash = part.IndexOf('-');
        if (dash < 0)
        {
            if (!Ipv4.TryParse(part, out first)) return RangeError.Invalid;
            last = first;
            return RangeError.None;
        }

        var left = part[..dash].Trim();
        var right = part[(dash + 1)..].Trim();
        if (!Ipv4.TryParse(left, out first))
        {
            if (!Ipv4.TryOctet(left, out var host) || !Ipv4.TryParse(local, out var own)) return RangeError.Invalid;
            first = (own & 0xFFFFFF00) | host;
        }
        if (!Ipv4.TryParse(right, out last))
        {
            if (!Ipv4.TryOctet(right, out var host)) return RangeError.Invalid;
            last = (first & 0xFFFFFF00) | host;
        }
        return last < first ? RangeError.Reversed : RangeError.None;
    }

    /// <summary>Targets in nmap syntax, built only from parsed numbers, never from the user's text.</summary>
    public IReadOnlyList<string> ToNmapTargets()
    {
        var result = new List<string>();
        for (var i = 0; i < Addresses.Count;)
        {
            var start = Addresses[i];
            var end = start;
            for (i++; i < Addresses.Count && Addresses[i] == end + 1 && Addresses[i] >> 8 == start >> 8; i++) end = Addresses[i];
            result.Add(start == end ? Ipv4.Format(start) : $"{Ipv4.Format(start)}-{end & 255}");
        }
        return result;
    }
}
