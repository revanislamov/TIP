using System.Text;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;

namespace Tip.Tests;

public class IdentifyTests
{
    private static readonly Vendor Random = new(VendorKind.Random, "");
    private static Vendor Made(string by) => new(VendorKind.Known, by);

    [Fact]
    public void Fibre_router_is_recognised_by_its_page_and_not_by_the_maker_of_its_chip() =>
        Assert.Equal(new(DeviceKind.Router, "Nokia GPON"), Fingerprint.Decide(new() { Vendor = Made("Example Electronics (Taicang)"), IsGateway = true, WebBody = "<title>GPON Home Gateway</title><script>var operatorCheck = 'ALCL';</script>" }));

    [Fact]
    public void Phones()
    {
        Assert.Equal(DeviceKind.Phone, Fingerprint.Decide(new() { Vendor = Random }).Kind);
        Assert.Equal(DeviceKind.Phone, Fingerprint.Decide(new() { Vendor = Made("Xiaomi Communications Co Ltd") }).Kind);
        Assert.Equal(DeviceKind.Phone, Fingerprint.Decide(new() { HostName = "Galaxy-A52" }).Kind);
        Assert.Equal(new(DeviceKind.Phone, "Apple iPhone15,2"), Fingerprint.Decide(new() { Vendor = Random, MdnsModel = "iPhone15,2" }));
    }

    [Fact]
    public void Private_mac_alone_is_no_phone_when_the_device_is_a_gateway_or_has_a_web_page()
    {
        Assert.Equal(DeviceKind.Router, Fingerprint.Decide(new() { Vendor = Random, IsGateway = true }).Kind);
        Assert.Equal(DeviceKind.Unknown, Fingerprint.Decide(new() { Vendor = Random, WebHead = "Panel | nginx" }).Kind);
    }

    [Fact]
    public void Other_devices()
    {
        Assert.Equal(new(DeviceKind.Printer, "HP LaserJet M404"), Fingerprint.Decide(new() { WebHead = "HP LaserJet M404 | HP HTTP Server", WebTitle = "HP LaserJet M404" }));
        Assert.Equal(DeviceKind.Printer, Fingerprint.Decide(new() { Services = ["_ipp._tcp.local"] }).Kind);
        Assert.Equal(new(DeviceKind.Camera, "Hikvision"), Fingerprint.Decide(new() { WebHead = "login | DNVRS-Webs", WebTitle = "login" }));
        Assert.Equal(new(DeviceKind.Router, "Example AC1200"), Fingerprint.Decide(new() { UpnpType = "urn:schemas-upnp-org:device:InternetGatewayDevice:1", UpnpMaker = "Example", UpnpModel = "AC1200" }));
        Assert.True(Fingerprint.Decide(new()).IsEmpty);
    }

    [Fact]
    public void Text_from_the_network_is_cleaned()
    {
        Assert.Equal("a b", Fingerprint.Clean(" a\r\n\0 b "));
        Assert.Equal(81, Fingerprint.Clean(new string('x', 500)).Length);
    }

    private static byte[] Answer(params byte[][] parts) => [0, 0, 0x84, 0, 0, 0, 0, 2, 0, 0, 0, 0, .. parts.SelectMany(p => p)];
    private static byte[] Label(string t) => [(byte)t.Length, .. Encoding.ASCII.GetBytes(t)];

    [Fact]
    public void Reads_multicast_dns_with_compressed_names()
    {
        byte[] name = [.. Label("_ipp"), .. Label("_tcp"), .. Label("local"), 0]; // starts at byte 12
        byte[] target = [.. Label("Office"), 0xC0, 12];
        byte[] text = Label("ty=Example 100");
        var packet = Answer(name, [0, 12, 0, 1, 0, 0, 0, 9, 0, (byte)target.Length], target, [0xC0, 12], [0, 16, 0, 1, 0, 0, 0, 9, 0, (byte)text.Length], text);
        var r = Mdns.Parse(packet);
        Assert.Equal(("_ipp._tcp.local", "Office._ipp._tcp.local"), (r[0].Name, r[0].Target));
        Assert.Equal("ty=Example 100", Assert.Single(r[1].Texts));
        for (var n = 0; n < packet.Length; n++) Assert.True(Mdns.Parse(packet[..n]).Count <= 2); // damaged packets do not throw
    }

    [Fact]
    public void A_name_that_points_to_itself_ends()
    {
        Assert.Empty(Mdns.Parse(Answer([0xC0, 12, 0, 12])));
        Assert.Empty(Mdns.Parse(Mdns.Query(["_ipp._tcp.local"]))); // a question is no answer
    }
}
