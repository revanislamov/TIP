namespace Tip.Core.Monitoring;

/// <summary>Words for the spoken alerts. English is read by a voice of the system, Azerbaijani is put together from recordings.</summary>
public static class Announcer
{
    /// <summary>More devices than this together are announced as an uplink.</summary>
    public const int UplinkAbove = 2;
    private const int MaxNumber = 9999;
    private const string Uplink = "uplink", Offline = "offline", Online = "online";

    /// <summary>Every recording that the Azerbaijani sentences need.</summary>
    public static IReadOnlyList<string> Recordings { get; } =
        [.. Enumerable.Range(1, 9).Concat(Enumerable.Range(1, 9).Select(t => t * 10)).Concat([100, 1000]).Select(n => n.ToString()), Uplink, Offline, Online];

    public static string English(int devices, bool returned)
    {
        var subject = devices == 1 ? "1 device" : $"{devices} devices";
        if (returned) return $"{subject} back online.";
        return devices > UplinkAbove ? $"Uplink down. {subject} went offline." : $"{subject} went offline.";
    }

    /// <summary>The recordings of one Azerbaijani sentence in their order.</summary>
    public static IReadOnlyList<string> Azerbaijani(int devices, bool returned)
    {
        var parts = new List<string>();
        if (!returned && devices > UplinkAbove) parts.Add(Uplink);
        var n = Math.Min(devices, MaxNumber);
        foreach (var unit in new[] { 1000, 100 })
        {
            if (n < unit) continue;
            if (n >= 2 * unit) parts.Add($"{n / unit}"); // "yüz", not "bir yüz"
            parts.Add($"{unit}");
            n %= unit;
        }
        if (n >= 10) { parts.Add($"{n / 10 * 10}"); n %= 10; }
        if (n > 0) parts.Add($"{n}");
        parts.Add(returned ? Online : Offline);
        return parts;
    }
}
