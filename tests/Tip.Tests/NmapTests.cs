using System.Text;
using Tip.Core.Net;
using Tip.Core.Nmap;

namespace Tip.Tests;

public class NmapTests
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE nmaprun>
        <nmaprun scanner="nmap" version="7.80">
        <taskprogress task="Connect Scan" time="1" percent="42.50" remaining="3" etc="4"/>
        <host><status state="up" reason="syn-ack"/>
        <address addr="192.0.2.10" addrtype="ipv4"/><address addr="00:11:22:33:44:55" addrtype="mac" vendor="Example"/>
        <hostnames><hostname name="printer.example" type="PTR"/></hostnames>
        <ports><extraports state="closed" count="98"/>
        <port protocol="tcp" portid="22"><state state="open"/><service name="ssh" product="OpenSSH" version="9.6" extrainfo="Ubuntu"/></port>
        <port protocol="tcp" portid="23"><state state="closed"/></port></ports>
        <os><osmatch name="Linux 5.X" accuracy="96"/><osmatch name="Linux 4.X" accuracy="90"/></os></host>
        <host><status state="down"/><address addr="192.0.2.11" addrtype="ipv4"/></host>
        <runstats><finished elapsed="2.1" exit="success"/><hosts up="1" down="1" total="2"/></runstats>
        </nmaprun>
        """;

    private static Task<NmapResult> Parse(string xml, Action<double>? progress = null) =>
        NmapXml.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(xml)), progress, null, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Reads_hosts_ports_and_progress()
    {
        var seen = new List<double>();
        var r = await Parse(Xml, seen.Add);
        Assert.Equal([42.5], seen);
        Assert.True(r.Completed);
        var h = Assert.Single(r.Hosts);
        Assert.Equal("192.0.2.10", h.Ip);
        Assert.Equal("00:11:22:33:44:55", h.Mac);
        Assert.Equal("printer.example", h.HostName);
        Assert.Equal("Linux 5.X", h.Os);
        var p = Assert.Single(h.Ports);
        Assert.Equal((22, "tcp", "ssh", "OpenSSH 9.6 Ubuntu"), (p.Number, p.Protocol, p.Service, p.Version));
    }

    [Fact]
    public async Task Truncated_output_keeps_complete_hosts()
    {
        var r = await Parse(Xml[..Xml.IndexOf("<host><status state=\"down\"", StringComparison.Ordinal)]);
        Assert.False(r.Completed);
        Assert.Single(r.Hosts);
    }

    [Fact]
    public async Task External_entities_are_not_read()
    {
        var evil = "<!DOCTYPE nmaprun [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><nmaprun><host><status state=\"up\"/><address addr=\"192.0.2.1\" addrtype=\"ipv4\"/><hostnames><hostname name=\"a\"/></hostnames></host>&x;</nmaprun>";
        Assert.False((await Parse(evil)).Completed);
    }

    [Theory]
    [InlineData(NmapProfile.Quick, "-F")]
    [InlineData(NmapProfile.Services, "-sV")]
    [InlineData(NmapProfile.OperatingSystem, "-O")]
    public void Arguments(NmapProfile profile, string flag)
    {
        Assert.True(IpRange.TryParse("192.0.2.1-3", null, out var r, out _));
        var a = NmapArguments.Build(profile, r!);
        Assert.Contains(flag, a);
        Assert.Equal(["-oX", "-"], a.Skip(a.ToList().IndexOf("-oX")).Take(2));
        Assert.Equal("192.0.2.1-3", a[^1]);
    }
}
