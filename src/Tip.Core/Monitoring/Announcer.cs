namespace Tip.Core.Monitoring;

/// <summary>
/// Words for the spoken alerts. Windows has no Azerbaijani voice, so the sentence is also written the way
/// a Turkish or a Russian voice has to read it to sound Azerbaijani.
/// </summary>
public static class Announcer
{
    /// <summary>More devices than this together are announced as an uplink.</summary>
    public const int UplinkAbove = 2;
    private const int MaxNumber = 9999;

    private sealed record Spelling(string[] Ones, string[] Tens, string Hundred, string Thousand, string Uplink, string Offline, string Online);

    // Order of preference for Azerbaijani text.
    private static readonly (string Voice, Spelling Words)[] Azerbaijani =
    [
        ("az", new(["", "bir", "iki", "üç", "dörd", "beş", "altı", "yeddi", "səkkiz", "doqquz"],
            ["", "on", "iyirmi", "otuz", "qırx", "əlli", "altmış", "yetmiş", "səksən", "doxsan"], "yüz", "min",
            "Aplink çıxdı.", "cihaz oflayn oldu.", "cihaz yenidən qoşuldu.")),
        ("tr", new(["", "bir", "iki", "üç", "dörd", "beş", "altı", "yeddi", "sekkiz", "dokguz"],
            ["", "on", "iyirmi", "otuz", "gırh", "elli", "altmış", "yetmiş", "seksen", "dohsan"], "yüz", "min",
            "Aplink çıhdı.", "cihaz oflayn oldu.", "cihaz yeniden goşuldu.")),
        ("ru", new(["", "бир", "ики", "уч", "дёрд", "беш", "алты", "едди", "секкиз", "доккуз"],
            ["", "он", "ийирми", "отуз", "гырх", "элли", "алтмыш", "етьмиш", "сэксян", "дохсан"], "юзз", "мин",
            "Аплинк чихды.", "джихаз оффлайн олду.", "джихаз енидэн гошулду.")),
    ];

    /// <param name="language">"az" or "en".</param>
    /// <param name="voices">Two-letter languages of the installed voices.</param>
    /// <returns>The voice to use and the text for it, or null when no installed voice can say it.</returns>
    public static (string Voice, string Text)? Say(string language, IReadOnlyCollection<string> voices, int devices, bool returned)
    {
        if (devices < 1) return null;
        if (language == "en")
        {
            if (!voices.Contains("en")) return null;
            var subject = devices == 1 ? "1 device" : $"{devices} devices";
            var text = returned ? $"{subject} back online." : $"{subject} went offline.";
            return ("en", !returned && devices > UplinkAbove ? "Uplink down. " + text : text);
        }
        foreach (var (voice, words) in Azerbaijani)
        {
            if (!voices.Contains(voice)) continue;
            var text = $"{Number(words, Math.Min(devices, MaxNumber))} {(returned ? words.Online : words.Offline)}";
            return (voice, !returned && devices > UplinkAbove ? $"{words.Uplink} {text}" : text);
        }
        return null;
    }

    private static string Number(Spelling w, int n)
    {
        var parts = new List<string>();
        if (n >= 1000) { if (n >= 2000) parts.Add(w.Ones[n / 1000]); parts.Add(w.Thousand); n %= 1000; }
        if (n >= 100) { if (n >= 200) parts.Add(w.Ones[n / 100]); parts.Add(w.Hundred); n %= 100; }
        if (n >= 10) { parts.Add(w.Tens[n / 10]); n %= 10; }
        if (n > 0) parts.Add(w.Ones[n]);
        return string.Join(' ', parts);
    }
}
