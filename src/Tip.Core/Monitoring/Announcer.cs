namespace Tip.Core.Monitoring;

/// <summary>Puts the spoken alerts together. Every sentence is a list of recordings from Assets/Voice/[language].</summary>
public static class Announcer
{
    /// <summary>More devices than this together are announced as an uplink.</summary>
    public const int UplinkAbove = 2;
    private const int MaxNumber = 9999;
    private const string Uplink = "uplink", Offline = "offline", Online = "online";

    /// <summary>Every recording that the sentences of a language need.</summary>
    public static IReadOnlyList<string> Recordings(string language) => language switch
    {
        "az" or "tr" => [.. Numbers([.. To(9), .. Steps(10), 100, 1000]), Uplink, Offline, Online],
        "en" => [.. Numbers([.. To(19), .. Steps(10)[1..], 100, 1000]), Uplink, .. Endings("one", "many")],
        "ru" => [.. Numbers([.. To(19), .. Steps(10)[1..], .. Steps(100), .. Steps(1000)]), Uplink, .. Endings("one", "few", "many")],
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    private static int[] To(int last) => [.. Enumerable.Range(1, last)];
    private static int[] Steps(int unit) => [.. To(9).Select(n => n * unit)];
    private static IEnumerable<string> Numbers(int[] numbers) => numbers.Select(n => $"{n}");
    private static IEnumerable<string> Endings(params string[] forms) => new[] { Offline, Online }.SelectMany(e => forms.Select(f => $"{e}-{f}"));

    /// <summary>The recordings of one sentence in their order.</summary>
    public static IReadOnlyList<string> Sentence(string language, int devices, bool returned)
    {
        var n = Math.Clamp(devices, 1, MaxNumber);
        var number = new List<int>();
        var turkic = language is "az" or "tr"; // the same grammar
        foreach (var unit in new[] { 1000, 100 })
        {
            var count = n / unit;
            n %= unit;
            if (count == 0) continue;
            if (language == "ru") { number.Add(count * unit); continue; } // "двести" is one word
            if (count > 1 || language == "en") number.Add(count); // "one hundred", but "yüz"
            number.Add(unit);
        }
        if (n >= (turkic ? 10 : 20)) { number.Add(n / 10 * 10); n %= 10; } // 11 to 19 are single words in English and Russian
        if (n > 0) number.Add(n);

        var end = returned ? Online : Offline;
        if (!turkic) end += "-" + Form(language, Math.Min(devices, MaxNumber));
        return [.. !returned && devices > UplinkAbove ? [Uplink] : Array.Empty<string>(), .. Numbers([.. number]), end];
    }

    /// <summary>одно устройство, два устройства, пять устройств.</summary>
    private static string Form(string language, int n) =>
        language == "en" ? n == 1 ? "one" : "many"
        : n % 100 is >= 11 and <= 14 ? "many"
        : (n % 10) switch { 1 => "one", >= 2 and <= 4 => "few", _ => "many" };
}
