using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Tip.Core.Net;

namespace Tip.Core.Nmap;

public enum NmapProfile { Quick, Ports, Services, OperatingSystem }

public sealed record NmapPort(int Number, string Protocol, string Service, string Version);
public sealed record NmapHost(string Ip, string Mac, string HostName, string Os, IReadOnlyList<NmapPort> Ports);
public sealed record NmapResult(IReadOnlyList<NmapHost> Hosts, bool Completed, string Error);

public static class NmapArguments
{
    public static IReadOnlyList<string> Build(NmapProfile profile, IpRange range)
    {
        string[] flags = profile switch
        {
            NmapProfile.Quick => ["-F"],
            NmapProfile.Ports => [],
            NmapProfile.Services => ["-sV"],
            NmapProfile.OperatingSystem => ["-O"],
            _ => throw new ArgumentOutOfRangeException(nameof(profile)),
        };
        return [.. flags, "-T4", "--stats-every", "1s", "-oX", "-", .. range.ToNmapTargets()];
    }
}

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
        if (Attr(h.Element("status"), "state") != "up") return null;
        string Address(string type) => Attr(h.Elements("address").FirstOrDefault(a => Attr(a, "addrtype") == type), "addr");

        var ports = new List<NmapPort>();
        foreach (var p in h.Elements("ports").Elements("port").Where(p => Attr(p.Element("state"), "state") == "open"))
        {
            var s = p.Element("service");
            var version = string.Join(' ', new[] { "product", "version", "extrainfo" }.Select(a => Attr(s, a)).Where(v => v.Length > 0));
            _ = int.TryParse(Attr(p, "portid"), NumberStyles.None, CultureInfo.InvariantCulture, out var number);
            ports.Add(new NmapPort(number, Attr(p, "protocol"), Attr(s, "name"), version));
        }
        return new NmapHost(Address("ipv4"), Address("mac"), Attr(h.Element("hostnames")?.Element("hostname"), "name"),
            Attr(h.Element("os")?.Element("osmatch"), "name"), ports);
    }
}
