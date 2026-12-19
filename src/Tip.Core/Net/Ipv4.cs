using System.Globalization;

namespace Tip.Core.Net;

/// <summary>Strict dotted-decimal IPv4 parsing. IPAddress.Parse also accepts "1" and octal forms.</summary>
public static class Ipv4
{
    public static bool TryParse(string? text, out uint value)
    {
        value = 0;
        var parts = text?.Split('.');
        if (parts is not { Length: 4 }) return false;
        foreach (var part in parts)
        {
            if (!TryOctet(part, out var octet)) return false;
            value = (value << 8) | octet;
        }
        return true;
    }

    /// <summary>False for addresses that can never belong to a device: 0.x.x.x, multicast and above.</summary>
    public static bool IsHost(uint v) => v >> 24 is > 0 and < 224;

    public static bool TryParseHost(string? text, out uint value) => TryParse(text, out value) && IsHost(value);

    internal static bool TryOctet(string part, out uint octet)
    {
        octet = 0;
        return part.Length is > 0 and <= 3 && (part.Length == 1 || part[0] != '0')
            && part.All(char.IsAsciiDigit)
            && uint.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out octet) && octet <= 255;
    }

    public static string Format(uint v) => $"{v >> 24}.{(v >> 16) & 255}.{(v >> 8) & 255}.{v & 255}";
}
