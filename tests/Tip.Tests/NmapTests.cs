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
        Assert.Equal("Linux 5.X (96%)", h.Os);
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

    [Fact]
    public async Task Reads_scripts_route_vendor_and_uncertain_ports()
    {
        const string xml = """
            <nmaprun><host><status state="up"/><address addr="192.0.2.10" addrtype="ipv4"/><address addr="00:11:22:33:44:55" addrtype="mac" vendor="Example"/>
            <ports><port protocol="tcp" portid="80"><state state="open"/><service name="http"/><script id="http-title" output="&#xa;Main page"/></port>
            <port protocol="udp" portid="161"><state state="open|filtered"/><service name="snmp"/></port></ports>
            <hostscript><script id="nbstat" output="NAME"/></hostscript>
            <trace><hop ttl="1" ipaddr="192.0.2.1"/><hop ttl="2" ipaddr="192.0.2.10"/></trace></host>
            <runstats><finished exit="success"/></runstats></nmaprun>
            """;
        var h = Assert.Single((await Parse(xml)).Hosts);
        Assert.Equal("Example", h.Vendor);
        Assert.Equal(new NmapScript("http-title", "Main page"), Assert.Single(h.Ports[0].Scripts!));
        Assert.Equal("open|filtered", h.Ports[1].State);
        Assert.Equal("nbstat", Assert.Single(h.Scripts!).Id);
        Assert.Equal(["1. 192.0.2.1", "2. 192.0.2.10"], h.Route!);
    }

    private static IReadOnlyList<string> Build(NmapSettings s)
    {
        Assert.True(IpRange.TryParse("192.0.2.1-3", null, out var r, out _));
        return NmapArguments.Build(s, r!);
    }

    [Theory]
    [InlineData("Quick", "-F")]
    [InlineData("Alive", "-sn")]
    [InlineData("ProfileServices", "-sV")]
    [InlineData("OperatingSystem", "-O")]
    [InlineData("ProfileUdp", "-sU")]
    [InlineData("Deep", "--traceroute")]
    public void Profiles_give_their_arguments(string id, string flag)
    {
        var a = Build(NmapCatalog.Profiles.Single(p => p.Id == id).Settings);
        Assert.Contains(flag, a);
        Assert.Equal(["-oX", "-", "192.0.2.1-3"], a.TakeLast(3));
    }

    [Fact]
    public void Every_option_id_in_a_profile_exists()
    {
        foreach (var (_, s) in NmapCatalog.Profiles)
        {
            Assert.Contains(NmapCatalog.Scans, o => o.Id == s.Scan);
            Assert.Contains(NmapCatalog.Ports, o => o.Id == s.Ports);
            Assert.Contains(NmapCatalog.Discovery, o => o.Id == s.Discovery);
            Assert.Contains(NmapCatalog.Speeds, o => o.Id == s.Speed);
            Assert.All(s.Extras, x => Assert.Contains(NmapCatalog.Extras, o => o.Id == x));
            Assert.All(s.Scripts, x => Assert.Contains(NmapCatalog.Scripts, o => o.Id == x));
        }
    }

    [Fact]
    public void Port_options_are_left_out_when_the_scan_has_no_ports()
    {
        var a = Build(new() { Scan = "ScanPing", Ports = "PortsAll", Extras = new HashSet<string> { "Services", "OsGuess", "NoNames" }, Scripts = new HashSet<string> { "ScriptDefault" } });
        Assert.DoesNotContain(a, x => x is "-p" or "-sV" or "-O" or "--script");
        Assert.Contains("-n", a);
    }

    [Fact]
    public void Options_are_not_repeated_and_scripts_are_joined()
    {
        var a = Build(new() { Extras = new HashSet<string> { "Services", "ServicesDeep", "Os", "OsGuess" }, Scripts = new HashSet<string> { "ScriptDefault", "ScriptVuln" } });
        Assert.Single(a, "-sV");
        Assert.Single(a, "-O");
        Assert.Contains("--version-all", a);
        Assert.Equal("default or (vuln and not (dos or brute or exploit or external))", a[a.ToList().IndexOf("--script") + 1]);
    }

    [Theory]
    [InlineData("22, 80;8000-8100", "22,80,8000-8100")]
    [InlineData("", null)]
    [InlineData("0", null)]
    [InlineData("65536", null)]
    [InlineData("90-80", null)]
    [InlineData("1-2-3", null)]
    [InlineData("80 -oN file", null)]
    [InlineData("--script=x", null)]
    public void Custom_ports_accept_only_numbers(string text, string? expected) => Assert.Equal(expected, NmapArguments.ParsePorts(text));

    [Fact]
    public void Raw_packets()
    {
        Assert.False(NmapArguments.NeedsRawPackets(new()));
        Assert.True(NmapArguments.NeedsRawPackets(new() { Scan = "ScanSyn" }));
        Assert.True(NmapArguments.NeedsRawPackets(new() { Extras = new HashSet<string> { "Os" } }));
    }
}
