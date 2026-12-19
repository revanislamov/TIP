using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Tip.Core.Net;

namespace Tip.Core.Nmap;

public sealed record NmapScript(string Id, string Output);
public sealed record NmapPort(int Number, string Protocol, string Service, string Version, string State = "open", IReadOnlyList<NmapScript>? Scripts = null);
public sealed record NmapHost(string Ip, string Mac, string HostName, string Os, IReadOnlyList<NmapPort> Ports,
    string Vendor = "", IReadOnlyList<NmapScript>? Scripts = null, IReadOnlyList<string>? Route = null);
public sealed record NmapResult(IReadOnlyList<NmapHost> Hosts, bool Completed, string Error);

public static class NmapXml
{
    /// <summary>Reads nmap XML while nmap is still writing it.</summary>
    public static async Task<NmapResult> ReadAsync(Stream xml, Action<double>? progress, Action<NmapHost>? found, CancellationToken ct)
    {
        var hosts = new List<NmapHost>();
        var completed = false;
        var error = "";
        try
        {
            using var r = XmlReader.Create(xml, new XmlReaderSettings { Async = true, DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            var more = await r.ReadAsync().ConfigureAwait(false);
            while (more)
            {
                ct.ThrowIfCancellationRequested();
                if (r.NodeType == XmlNodeType.Element && r.Name == "host")
                {
                    // ReadFrom already moves to the node after the element.
                    var element = (XElement)await XNode.ReadFromAsync(r, ct).ConfigureAwait(false);
                    if (ToHost(element) is { } host) { hosts.Add(host); found?.Invoke(host); }
                    more = !r.EOF;
                    continue;
                }
                if (r.NodeType == XmlNodeType.Element && r.Name == "taskprogress")
                {
                    if (double.TryParse(r.GetAttribute("percent"), CultureInfo.InvariantCulture, out var p)) progress?.Invoke(p);
                }
                else if (r.NodeType == XmlNodeType.Element && r.Name == "finished")
                {
                    completed = r.GetAttribute("exit") == "success";
                    error = r.GetAttribute("errormsg") ?? "";
                }
                more = await r.ReadAsync().ConfigureAwait(false);
            }
        }
        catch (XmlException) { completed = false; } // nmap stopped in the middle
        return new NmapResult(hosts, completed, error);
    }

    private static NmapHost? ToHost(XElement h)
    {
        static string Attr(XElement? e, string name) => (string?)e?.Attribute(name) ?? "";
        static List<NmapScript> Scripts(XElement? e) => [.. (e?.Elements("script") ?? []).Select(s => new NmapScript(Attr(s, "id"), Attr(s, "output").Trim('\r', '\n'))).Where(s => s.Output.Trim().Length > 0)];
        if (Attr(h.Element("status"), "state") is not ("up" or "unknown")) return null; // a list scan reports "unknown"
        string Address(string type) => Attr(h.Elements("address").FirstOrDefault(a => Attr(a, "addrtype") == type), "addr");

        var ports = new List<NmapPort>();
        foreach (var p in h.Elements("ports").Elements("port"))
        {
            var state = Attr(p.Element("state"), "state");
            if (state is not ("open" or "open|filtered" or "unfiltered")) continue;
            var s = p.Element("service");
            var version = string.Join(' ', new[] { "product", "version", "extrainfo" }.Select(a => Attr(s, a)).Where(v => v.Length > 0));
            _ = int.TryParse(Attr(p, "portid"), NumberStyles.None, CultureInfo.InvariantCulture, out var number);
            ports.Add(new NmapPort(number, Attr(p, "protocol"), Attr(s, "name"), version, state, Scripts(p)));
        }

        var os = h.Element("os")?.Element("osmatch");
        var osText = Attr(os, "name");
        if (osText.Length > 0 && Attr(os, "accuracy") is { Length: > 0 } sure and not "100") osText += $" ({sure}%)";
        var route = (h.Element("trace")?.Elements("hop") ?? []).Select(x => string.Join(" ", new[] { Attr(x, "ttl") + ".", Attr(x, "ipaddr"), Attr(x, "host") }.Where(t => t.Length > 0))).ToList();
        return new NmapHost(Address("ipv4"), Address("mac"), Attr(h.Element("hostnames")?.Element("hostname"), "name"), osText, ports,
            Attr(h.Elements("address").FirstOrDefault(a => Attr(a, "addrtype") == "mac"), "vendor"), Scripts(h.Element("hostscript")), route);
    }
}
