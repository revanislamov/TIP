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
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cells = Split(line);
            if (columns is null && accepted.Count == 0 && rejected.Count == 0)
            {
                var mapped = Array.ConvertAll(cells, c => Headers.GetValueOrDefault(c));
                if (mapped.Contains("ip")) { columns = mapped; continue; }
            }
            var device = ToDevice(cells, columns);
            if (device is null) rejected.Add(new(i + 1, line.Trim(), RejectReason.NoIp));
            else if (existingIps.Contains(device.Ip)) rejected.Add(new(i + 1, line.Trim(), RejectReason.AlreadyExists));
            else if (!seen.Add(device.Ip)) rejected.Add(new(i + 1, line.Trim(), RejectReason.Duplicate));
            else accepted.Add(device);
        }
        return new ParsedList(accepted, rejected);
    }

    private static string[] Split(string line)
    {
        string[] cells;
        if (line.Contains('\t')) cells = line.Split('\t');
        else if (line.Contains(';')) cells = line.Split(';');
        else if (line.Contains(',')) cells = Csv.Read(new StringReader(line)).First();
        else cells = line.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        return Array.ConvertAll(cells, c => c.Trim().Trim('"').Trim());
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
        if (!Ipv4.TryParse(v.GetValueOrDefault("ip"), out _)) return null;
        return new Device
        {
            Ip = v["ip"], Name = v.GetValueOrDefault("name", ""), Group = v.GetValueOrDefault("group", ""),
            Note = v.GetValueOrDefault("note", ""), Location = v.GetValueOrDefault("location", ""),
            Mac = Mac.MacAddress.Format(v.GetValueOrDefault("mac")),
        };
    }
}
