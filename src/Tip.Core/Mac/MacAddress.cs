namespace Tip.Core.Mac;

public static class MacAddress
{
    /// <summary>Returns 12 upper-case hex digits, or null when the text is not a MAC address.</summary>
    public static string? Normalize(string? text)
    {
        if (text is null) return null;
        Span<char> digits = stackalloc char[12];
        var n = 0;
        foreach (var c in text)
        {
            if (c is ':' or '-' or '.' or ' ') continue;
            if (!char.IsAsciiHexDigit(c) || n == 12) return null;
            digits[n++] = char.ToUpperInvariant(c);
        }
        return n == 12 ? new string(digits) : null;
    }

    public static string Format(string? text)
    {
        var mac = Normalize(text);
        return mac is null ? "" : string.Join(':', Enumerable.Range(0, 6).Select(i => mac.Substring(i * 2, 2)));
    }
}
