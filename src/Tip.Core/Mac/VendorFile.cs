using System.Globalization;
using System.Text.RegularExpressions;
using Tip.Core.Data;

namespace Tip.Core.Mac;

/// <summary>Builds vendors.txt on the user's computer from public lists. The official IEEE registry always wins.</summary>
public static partial class VendorFile
{
    public const string FileName = "vendors.txt";

    /// <summary>A complete set has about 59,000 records. Fewer than this means a damaged download.</summary>
    public const int MinimumRecords = 40_000;

    private static readonly string[] Sources =
    [
        "https://standards-oui.ieee.org/oui/oui.csv",
        "https://standards-oui.ieee.org/oui28/mam.csv",
        "https://standards-oui.ieee.org/oui36/oui36.csv",
        "https://standards-oui.ieee.org/iab/iab.csv",
    ];

    /// <summary>They fill gaps in the IEEE data. The result is complete without them, so a failure is ignored.</summary>
    private static readonly string[] ExtraSources =
    [
        "https://www.wireshark.org/download/automated/data/manuf",
        "https://raw.githubusercontent.com/royhills/arp-scan/master/mac-vendor.txt", // virtual machines
        "https://gist.githubusercontent.com/aallan/b4bb86db86079509e6159810ae9bd3e4/raw/846ae1b646ab0f4d646af9115e47365f4118e5f6/mac-vendor.txt",
    ];

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <param name="csvFiles">IEEE files.</param>
    /// <param name="extraFiles">"PREFIX, tab, name" or the Wireshark format "PREFIX/bits, tab, short name, tab, name".</param>
    /// <returns>The number of prefixes written.</returns>
    public static int Build(IEnumerable<TextReader> csvFiles, TextWriter output, IEnumerable<TextReader>? extraFiles = null)
    {
        var names = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Add(string prefix, string text)
        {
            var name = Spaces().Replace(text, " ").Trim();
            if (prefix.Length is not (6 or 7 or 9) || !prefix.All(char.IsAsciiHexDigit)) return;
            // These are parents of longer prefixes, not vendors.
            if (name.Length == 0 || name.StartsWith("IEEE Registration Authority", StringComparison.OrdinalIgnoreCase)) return;
            names.TryAdd(prefix, name);
        }

        foreach (var file in csvFiles)
            foreach (var row in Csv.Read(file))
                if (row.Length >= 3) Add(row[1].Trim().ToUpperInvariant(), row[2]);
        foreach (var file in extraFiles ?? [])
            while (file.ReadLine() is { } line)
                if (ParseExtra(line) is { } e) Add(e.Prefix, e.Name);

        output.Write("# MAC prefix, tab, company. Built on this computer from the IEEE public listings and other public lists.\n");
        foreach (var (prefix, name) in names) output.Write($"{prefix}\t{name}\n");
        return names.Count;
    }

    private static (string Prefix, string Name)? ParseExtra(string line)
    {
        if (line.Length == 0 || line[0] == '#') return null;
        var cells = line.Split('\t');
        if (cells.Length < 2) return null;
        var slash = cells[0].IndexOf('/');
        var prefix = (slash < 0 ? cells[0] : cells[0][..slash]).Trim().Replace(":", "").ToUpperInvariant();
        if (slash >= 0)
        {
            if (!int.TryParse(cells[0][(slash + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var bits) || bits % 4 != 0 || bits / 4 > prefix.Length) return null;
            prefix = prefix[..(bits / 4)];
        }
        var isWireshark = cells[0].Contains(':');
        var name = isWireshark && cells.Length > 2 && cells[2].Trim().Length > 0 ? cells[2] : cells[1];
        return name.Contains('?') ? null : (prefix, name); // the old list marks guesses with a question mark
    }

    private static async Task<TextReader> GetAsync(HttpClient http, string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("TIP/1.0");
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return new StringReader(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }

    /// <summary>Downloads the lists and replaces <paramref name="targetPath"/> only when the result is complete.</summary>
    public static async Task<int> DownloadAsync(HttpClient http, string targetPath, IProgress<double>? progress, CancellationToken ct)
    {
        List<TextReader> official = [], extra = [];
        double steps = Sources.Length + ExtraSources.Length;
        foreach (var url in Sources)
        {
            progress?.Report(official.Count / steps);
            official.Add(await GetAsync(http, url, ct).ConfigureAwait(false));
        }
        for (var i = 0; i < ExtraSources.Length; i++)
        {
            progress?.Report((Sources.Length + i) / steps);
            try { extra.Add(await GetAsync(http, ExtraSources[i], ct).ConfigureAwait(false)); }
            catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested)) { }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetPath))!);
        var temp = targetPath + ".tmp";
        try
        {
            int count;
            await using (var writer = new StreamWriter(temp)) count = Build(official, writer, extra);
            if (count < MinimumRecords) throw new InvalidDataException($"Only {count} records were received.");
            File.Move(temp, targetPath, true);
            progress?.Report(1);
            return count;
        }
        finally { File.Delete(temp); }
    }
}
