using System.Text.RegularExpressions;
using Tip.Core.Data;

namespace Tip.Core.Mac;

/// <summary>Builds vendors.txt from the official IEEE registry CSV files.</summary>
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

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <returns>The number of prefixes written.</returns>
    public static int Build(IEnumerable<TextReader> csvFiles, TextWriter output)
    {
        var names = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in csvFiles)
            foreach (var row in Csv.Read(file))
            {
                if (row.Length < 3) continue;
                var prefix = row[1].Trim().ToUpperInvariant();
                var name = Spaces().Replace(row[2], " ").Trim();
                if (prefix.Length is not (6 or 7 or 9) || !prefix.All(char.IsAsciiHexDigit)) continue;
                // These are parents of longer prefixes, not vendors.
                if (name.Length == 0 || name.Equals("IEEE Registration Authority", StringComparison.OrdinalIgnoreCase)) continue;
                names.TryAdd(prefix, name);
            }
        output.Write("# MAC prefix, tab, company. Built from the IEEE Registration Authority public listings.\n");
        foreach (var (prefix, name) in names) output.Write($"{prefix}\t{name}\n");
        return names.Count;
    }

    /// <summary>Downloads the IEEE files and replaces <paramref name="targetPath"/> only when the result is complete.</summary>
    public static async Task<int> DownloadAsync(HttpClient http, string targetPath, IProgress<double>? progress, CancellationToken ct)
    {
        var texts = new List<TextReader>();
        for (var i = 0; i < Sources.Length; i++)
        {
            progress?.Report((double)i / Sources.Length);
            using var request = new HttpRequestMessage(HttpMethod.Get, Sources[i]);
            request.Headers.UserAgent.ParseAdd("TIP/1.0");
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            texts.Add(new StringReader(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false)));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetPath))!);
        var temp = targetPath + ".tmp";
        try
        {
            int count;
            await using (var writer = new StreamWriter(temp)) count = Build(texts, writer);
            if (count < MinimumRecords) throw new InvalidDataException($"Only {count} records were received.");
            File.Move(temp, targetPath, true);
            progress?.Report(1);
            return count;
        }
        finally { File.Delete(temp); }
    }
}
