using Tip.Core.Mac;
using Tip.Core.Net;
using Row = System.Collections.Generic.IReadOnlyDictionary<string, string>;

namespace Tip.Core.MikroTik;

/// <param name="Port">The router port or wireless interface where the device is seen.</param>
public sealed record RouterClient(string Ip, string Mac, string Name, string Port, string Vlan, string Model);
/// <param name="Range">The network of the VLAN as a scan range, or empty.</param>
public sealed record RouterVlan(string Id, string Name, string Interface, string Ports, string Address, string Range);
public sealed record RouterPort(string Name, string Type, bool Running, bool Disabled, string Mac, string Comment, int Devices);
public sealed record RouterSnapshot(string Identity, string Board, string Version, string Uptime,
    IReadOnlyList<RouterClient> Clients, IReadOnlyList<RouterVlan> Vlans, IReadOnlyList<RouterPort> Ports);

/// <summary>Reads devices, VLANs and ports from a MikroTik router and joins its tables by MAC address.</summary>
public static class RouterReader
{
    private static readonly string[] WirelessMenus = ["/interface/wireless/registration-table", "/interface/wifi/registration-table", "/caps-man/registration-table"];
    private static readonly string[] Menus =
    [
        "/system/identity", "/system/resource", "/interface", "/interface/vlan", "/interface/bridge/vlan", "/interface/bridge/host",
        "/ip/address", "/ip/arp", "/ip/dhcp-server/lease", "/ip/neighbor", .. WirelessMenus,
    ];

    public static async Task<RouterSnapshot> ReadAsync(RouterOsClient client, CancellationToken ct)
    {
        var tables = new Dictionary<string, IReadOnlyList<Row>>();
        foreach (var menu in Menus) tables[menu] = await client.PrintAsync(menu, ct).ConfigureAwait(false);
        return Join(tables);
    }

    private sealed class Found { public string Ip = "", Name = "", Port = "", Vlan = "", Model = ""; }

    /// <summary>The first of the values that is not empty.</summary>
    private static string V(Row r, params string[] keys) => keys.Select(k => r.GetValueOrDefault(k, "")).FirstOrDefault(v => v.Length > 0) ?? "";
    private static bool On(Row r, string key) => r.GetValueOrDefault(key) is "true" or "yes";
    private static string[] Split(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static RouterSnapshot Join(IReadOnlyDictionary<string, IReadOnlyList<Row>> tables)
    {
        IReadOnlyList<Row> Rows(string menu) => tables.GetValueOrDefault(menu) ?? [];

        var vlanIds = Rows("/interface/vlan").GroupBy(v => V(v, "name")).ToDictionary(g => g.Key, g => V(g.First(), "vlan-id"));
        var own = Rows("/interface").Select(i => MacAddress.Normalize(V(i, "mac-address"))).OfType<string>().ToHashSet();
        var byMac = new Dictionary<string, Found>();
        Found? Get(string text)
        {
            var mac = MacAddress.Normalize(text);
            if (mac is null or "000000000000" || own.Contains(mac)) return null;
            if (!byMac.TryGetValue(mac, out var f)) byMac.Add(mac, f = new Found());
            return f;
        }

        foreach (var h in Rows("/interface/bridge/host"))
        {
            if (On(h, "local") || Get(V(h, "mac-address")) is not { } f) continue;
            f.Port = V(h, "on-interface", "interface");
            if (f.Vlan.Length == 0) f.Vlan = V(h, "vid");
        }
        foreach (var a in Rows("/ip/arp"))
        {
            if (On(a, "disabled") || On(a, "invalid") || Get(V(a, "mac-address")) is not { } f) continue;
            f.Ip = V(a, "address");
            var on = V(a, "interface");
            if (vlanIds.TryGetValue(on, out var id)) f.Vlan = id;
            if (f.Port.Length == 0) f.Port = on;
        }
        foreach (var l in Rows("/ip/dhcp-server/lease"))
        {
            if (On(l, "disabled") || Get(V(l, "active-mac-address", "mac-address")) is not { } f) continue;
            if (f.Ip.Length == 0) f.Ip = V(l, "active-address", "address");
            f.Name = V(l, "comment", "host-name");
        }
        foreach (var n in Rows("/ip/neighbor"))
        {
            if (Get(V(n, "mac-address")) is not { } f) continue;
            if (f.Ip.Length == 0) f.Ip = V(n, "address4", "address");
            if (f.Name.Length == 0) f.Name = V(n, "identity");
            f.Model = string.Join(' ', new[] { V(n, "platform"), V(n, "board") }.Where(t => t.Length > 0));
            if (f.Port.Length == 0) f.Port = Split(V(n, "interface")).FirstOrDefault() ?? "";
        }
        foreach (var w in WirelessMenus.SelectMany(Rows))
            if (Get(V(w, "mac-address")) is { } f && V(w, "interface") is { Length: > 0 } port) f.Port = port;

        // A neighbour can have only an IPv6 address, which TIP does not ping.
        var clients = byMac.Select(c => new RouterClient(Ipv4.TryParse(c.Value.Ip, out _) ? c.Value.Ip : "", MacAddress.Format(c.Key), c.Value.Name, c.Value.Port, c.Value.Vlan, c.Value.Model))
            .OrderBy(c => Ipv4.TryParse(c.Ip, out var ip) ? ip : uint.MaxValue).ThenBy(c => c.Mac, StringComparer.Ordinal).ToList();
        var counts = clients.CountBy(c => c.Port).ToDictionary();
        var ports = Rows("/interface").Select(i => new RouterPort(V(i, "name"), V(i, "type"), On(i, "running"), On(i, "disabled"), V(i, "mac-address"), V(i, "comment"), counts.GetValueOrDefault(V(i, "name")))).ToList();
        var resource = Rows("/system/resource").FirstOrDefault() ?? new Dictionary<string, string>();
        return new RouterSnapshot(Rows("/system/identity").Select(r => V(r, "name")).FirstOrDefault() ?? "",
            V(resource, "board-name"), V(resource, "version"), V(resource, "uptime"), clients, Vlans(Rows), ports);
    }

    private static List<RouterVlan> Vlans(Func<string, IReadOnlyList<Row>> rows)
    {
        var addresses = rows("/ip/address").Where(a => !On(a, "disabled")).GroupBy(a => V(a, "interface")).ToDictionary(g => g.Key, g => V(g.First(), "address"));
        var list = new List<RouterVlan>();
        foreach (var v in rows("/interface/vlan"))
        {
            var address = addresses.GetValueOrDefault(V(v, "name"), "");
            list.Add(new RouterVlan(V(v, "vlan-id"), V(v, "name"), V(v, "interface"), "", address, ToRange(address)));
        }
        foreach (var v in rows("/interface/bridge/vlan"))
        {
            var ports = string.Join(", ", Split(V(v, "tagged", "current-tagged")).Select(p => p + " (T)").Concat(Split(V(v, "untagged", "current-untagged"))));
            foreach (var id in Split(V(v, "vlan-ids")))
            {
                var i = list.FindIndex(x => x.Id == id);
                if (i < 0) list.Add(new RouterVlan(id, V(v, "comment"), V(v, "bridge"), ports, "", ""));
                else list[i] = list[i] with { Ports = string.Join(", ", new[] { list[i].Ports, ports }.Where(p => p.Length > 0)) };
            }
        }
        return [.. list.OrderBy(v => int.TryParse(v.Id.Split('-')[0], out var n) ? n : int.MaxValue)];
    }

    private static string ToRange(string address)
    {
        var slash = address.IndexOf('/');
        if (slash < 0 || !Ipv4.TryParse(address[..slash], out var ip) || !int.TryParse(address[(slash + 1)..], out var bits) || bits is < 16 or > 30) return "";
        return $"{Ipv4.Format(ip & (uint.MaxValue << (32 - bits)))}/{bits}";
    }
}
