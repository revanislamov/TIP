namespace Tip.Core.Mac;

public enum VendorKind { Unknown, Known, Random }

public readonly record struct Vendor(VendorKind Kind, string Name)
{
    /// <summary>The short name that people know.</summary>
    public string Brand => Mac.Brand.Short(Name);
}

/// <summary>Vendor names by MAC prefix (9, 7 or 6 hex digits), held in memory.</summary>
public sealed class VendorDatabase
{
    private static readonly int[] Lengths = [9, 7, 6];
    private readonly Dictionary<string, string> _names;

    private VendorDatabase(Dictionary<string, string> names) => _names = names;

    public static VendorDatabase Empty { get; } = new([]);
    public int Count => _names.Count;

    /// <summary>Reads "PREFIX, tab, name" lines. Comments start with #. Damaged lines are skipped.</summary>
    public static VendorDatabase Load(TextReader reader)
    {
        var names = new Dictionary<string, string>(60_000, StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var tab = line.IndexOf('\t');
            if (tab is not (6 or 7 or 9) || line[0] == '#' || tab + 1 >= line.Length) continue;
            names[line[..tab]] = line[(tab + 1)..];
        }
        names.TrimExcess();
        return new VendorDatabase(names);
    }

    /// <summary>Loads the first file that exists and has records.</summary>
    public static VendorDatabase LoadFirst(params IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            try
            {
                if (!File.Exists(path)) continue;
                using var reader = new StreamReader(path);
                var db = Load(reader);
                if (db.Count > 0) return db;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return Empty;
    }

    public Vendor Lookup(string? macText)
    {
        var mac = MacAddress.Normalize(macText);
        if (mac is null) return default;
        foreach (var length in Lengths)
            if (_names.TryGetValue(mac[..length], out var name)) return new Vendor(VendorKind.Known, name);
        // Checked last: a few old and virtual cards have a registered name although they use this bit.
        return mac[1] is '2' or '6' or 'A' or 'E' ? new Vendor(VendorKind.Random, "") : default;
    }
}
