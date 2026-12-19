using Tip.Core.Net;

namespace Tip.Core.Data;

public enum RejectReason { NoIp, Duplicate, AlreadyExists }

public sealed record RejectedLine(int Line, string Text, RejectReason Reason);

public sealed record ParsedList(IReadOnlyList<Device> Accepted, IReadOnlyList<RejectedLine> Rejected);

/// <summary>Reads a pasted device list: Excel cells (tabs), CSV, or "IP name" lines.</summary>
public static class DeviceListParser
{
    private static readonly Dictionary<string, string> Headers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ip"] = "ip", ["ip address"] = "ip", ["ip ünvan"] = "ip", ["ip ünvanı"] = "ip",
        ["ad"] = "name", ["adı"] = "name", ["name"] = "name", ["cihaz"] = "name", ["device"] = "name",
        ["qrup"] = "group", ["group"] = "group", ["qeyd"] = "note", ["note"] = "note", ["notes"] = "note",
        ["yer"] = "location", ["kabel yeri"] = "location", ["location"] = "location", ["cable location"] = "location",
        ["mac"] = "mac", ["mac address"] = "mac", ["mac ünvan"] = "mac",
    };
    private static readonly string[] DefaultOrder = ["name", "group", "note", "location"];

    public static ParsedList Parse(string text, IReadOnlySet<string> existingIps)
    {
        var accepted = new List<Device>();
        var rejected = new List<RejectedLine>();
        var seen = new HashSet<string>();
        string?[]? columns = null;
        char? separator = null; // known after a header
        foreach (var (number, line) in Records(text))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var used = separator ?? FindSeparator(line);
            var cells = used is { } s ? Split(line, s) : line.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            cells = Array.ConvertAll(cells, c => string.Join(' ', c.Split((char[]?)['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim());
            if (columns is null && accepted.Count == 0 && rejected.Count == 0)
            {
                var mapped = Array.ConvertAll(cells, c => Headers.GetValueOrDefault(c));
                if (mapped.Contains("ip")) { (columns, separator) = (mapped, used); continue; }
            }
            var device = ToDevice(cells, columns);
            if (device is null) rejected.Add(new(number, line.Trim(), RejectReason.NoIp));
            else if (existingIps.Contains(device.Ip)) rejected.Add(new(number, line.Trim(), RejectReason.AlreadyExists));
            else if (!seen.Add(device.Ip)) rejected.Add(new(number, line.Trim(), RejectReason.Duplicate));
            else accepted.Add(device);
        }
        return new ParsedList(accepted, rejected);
    }

    /// <summary>End of a cell in quotes that starts here, or -1. A lone quote, as in 19" monitor, is normal text.</summary>
    private static int QuoteEnd(string text, int start)
    {
        if (start >= text.Length || text[start] != '"') return -1;
        for (var i = start + 1; i < text.Length; i++)
        {
            if (text[i] != '"') continue;
            if (i + 1 < text.Length && text[i + 1] == '"') { i++; continue; }
            return i + 1 == text.Length || text[i + 1] is '\t' or ';' or ',' or '\r' or '\n' ? i : -1;
        }
        return -1;
    }

    /// <summary>Splits into rows. Excel puts a cell with a line break in quotes, so such a row has several lines.</summary>
    private static IEnumerable<(int Number, string Text)> Records(string text)
    {
        var (start, line, first, cell) = (0, 1, 1, true);
        for (var i = 0; i < text.Length; i++)
        {
            if (cell && QuoteEnd(text, i) is var end and > 0)
            {
                line += text.AsSpan(i, end - i).Count('\n');
                i = end;
                cell = false;
            }
            else if (text[i] == '\n')
            {
                yield return (first, text[start..i].TrimEnd('\r'));
                (start, first, cell) = (i + 1, ++line, true);
            }
            else cell = text[i] is '\t' or ';' or ',';
        }
        if (start < text.Length) yield return (first, text[start..].TrimEnd('\r'));
    }

    /// <summary>A tab, or else the first comma or semicolon outside quotes.</summary>
    private static char? FindSeparator(string line)
    {
        char? found = null;
        var cell = true;
        for (var i = 0; i < line.Length; i++)
        {
            if (cell && QuoteEnd(line, i) is var end and > 0) { i = end; cell = false; continue; }
            cell = line[i] is '\t' or ';' or ',';
            if (line[i] == '\t') return '\t';
            if (cell) found ??= line[i];
        }
        return found;
    }

    private static string[] Split(string line, char separator)
    {
        var cells = new List<string>();
        for (var i = 0; ; i++)
        {
            var quote = QuoteEnd(line, i);
            var end = line.IndexOf(separator, quote > 0 ? quote : Math.Min(i, line.Length));
            if (end < 0) end = line.Length;
            cells.Add(quote > 0 && quote + 1 == end ? line[(i + 1)..quote].Replace("\"\"", "\"") : line[Math.Min(i, end)..end]);
            if (end == line.Length) return [.. cells];
            i = end;
        }
    }

    private static Device? ToDevice(string[] cells, string?[]? columns)
    {
        var v = new Dictionary<string, string>();
        if (columns is not null)
        {
            for (var i = 0; i < Math.Min(cells.Length, columns.Length); i++)
                if (columns[i] is { } key) v.TryAdd(key, cells[i]);
        }
        else
        {
            var ip = Array.FindIndex(cells, c => Ipv4.TryParse(c, out _));
            if (ip < 0) return null;
            v["ip"] = cells[ip];
            var rest = cells.Where((_, i) => i != ip).ToArray();
            for (var i = 0; i < Math.Min(rest.Length, DefaultOrder.Length); i++) v[DefaultOrder[i]] = rest[i];
        }
        if (!Ipv4.TryParseHost(v.GetValueOrDefault("ip"), out _)) return null;
        return new Device
        {
            Ip = v["ip"], Name = v.GetValueOrDefault("name", ""), Group = v.GetValueOrDefault("group", ""),
            Note = v.GetValueOrDefault("note", ""), Location = v.GetValueOrDefault("location", ""),
            Mac = Mac.MacAddress.Format(v.GetValueOrDefault("mac")),
        };
    }
}
