using System.Text;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;

namespace Tip.Tests;

public class DiscoveryTests
{
    [Theory]
    [InlineData("Hangzhou Hikvision Digital Technology Co.,Ltd.", "Hikvision")]
    [InlineData("TP-LINK TECHNOLOGIES CO.,LTD.", "TP-Link")]
    [InlineData("TP-Link Systems Inc", "TP-Link")]
    [InlineData("Routerboard.com", "MikroTik")]
    [InlineData("Ubiquiti Inc", "Ubiquiti")]
    [InlineData("Aruba, a Hewlett Packard Enterprise Company", "Aruba")]
    [InlineData("Hewlett Packard Enterprise", "HPE")]
    [InlineData("Hewlett Packard", "HP")]
    [InlineData("Cisco Systems, Inc", "Cisco")]
    [InlineData("Cisco-Linksys, LLC", "Linksys")]
    [InlineData("Cisco Meraki", "Cisco Meraki")]
    [InlineData("Fortinet, Inc.", "Fortinet")]
    [InlineData("Ruijie Networks Co.,LTD", "Ruijie")]
    [InlineData("zte corporation", "ZTE")]
    [InlineData("Intel Corporate", "Intel")]
    [InlineData("Intelbras", "Intelbras")]
    [InlineData("SHENZHEN BILIAN ELECTRONIC CO.，LTD", "Bilian")]
    [InlineData("Hui Zhou Gaoshengda Technology Co.,LTD", "Gaoshengda")]
    [InlineData("Example Networks", "Example")]
    [InlineData("Private", "")]
    [InlineData("", "")]
    public void Legal_names_become_brands(string legal, string brand) => Assert.Equal(brand, Brand.Short(legal));

    [Theory]
    [InlineData("DS-7608NI-K2/8P", "", "Hikvision", "DS-7608NI-K2/8P", DeviceKind.Recorder)]
    [InlineData("DS-2CD2043G2-I", "", "Hikvision", "DS-2CD2043G2-I", DeviceKind.Camera)]
    [InlineData("DS-3E0318P-E", "", "Hikvision", "DS-3E0318P-E", DeviceKind.Switch)]
    [InlineData("DS-K1T341", "", "Hikvision", "DS-K1T341", DeviceKind.FaceTerminal)]
    [InlineData("DS-K1T341CMF", "Hikvision", "Hikvision", "DS-K1T341CMF", DeviceKind.FaceTerminal)]
    [InlineData("DS-K1T804AMF", "", "Hikvision", "DS-K1T804AMF", DeviceKind.AccessControl)]
    [InlineData("DS-K2604T", "", "Hikvision", "DS-K2604T", DeviceKind.AccessControl)]
    [InlineData("DS-KH6320-WTE1", "", "Hikvision", "DS-KH6320-WTE1", DeviceKind.Intercom)]
    [InlineData("iDS-7208HUHI-M1/S", "", "Hikvision", "iDS-7208HUHI-M1/S", DeviceKind.Dvr)]
    [InlineData("DHI-ASI7213X-T1", "", "Dahua", "DHI-ASI7213X-T1", DeviceKind.FaceTerminal)]
    [InlineData("DHI-VTO2202F-P", "", "Dahua", "DHI-VTO2202F-P", DeviceKind.Intercom)]
    [InlineData("DHI-XVR5108HS-I3", "", "Dahua", "DHI-XVR5108HS-I3", DeviceKind.Dvr)]
    [InlineData("DHI-NVR4108HS-4KS2", "", "Dahua", "DHI-NVR4108HS-4KS2", DeviceKind.Recorder)]
    [InlineData("SpeedFace-V5L", "", "ZKTeco", "SpeedFace-V5L", DeviceKind.FaceTerminal)]
    [InlineData("AXIS P3265-LVE Network Camera", "Axis", "Axis", "AXIS P3265-LVE", DeviceKind.Camera)]
    [InlineData("DH-IPC-HFW2431S", "", "Dahua", "DH-IPC-HFW2431S", DeviceKind.Camera)]
    [InlineData("U7PG2", "Ubiquiti", "Ubiquiti", "UAP-AC-Pro", DeviceKind.AccessPoint)]
    [InlineData("USW-24-PoE, 6.6.55", "Ubiquiti", "Ubiquiti", "USW-24-PoE", DeviceKind.Switch)]
    [InlineData("UDM-Pro", "Ubiquiti", "Ubiquiti", "UDM-Pro", DeviceKind.Router)]
    [InlineData("ArubaOS (MODEL: AP-515), Version 8", "Aruba", "Aruba", "AP-515", DeviceKind.AccessPoint)]
    [InlineData("Cisco IOS Software, C2960X Software (C2960X-UNIVERSALK9-M)", "Cisco", "Cisco", "C2960X", DeviceKind.Switch)]
    [InlineData("C3850-24T", "Cisco", "Cisco", "C3850-24T", DeviceKind.Switch)]
    [InlineData("C9130AXI", "Cisco", "Cisco", "C9130AXI", DeviceKind.AccessPoint)]
    [InlineData("C9300-48P", "Cisco", "Cisco", "C9300-48P", DeviceKind.Switch)]
    [InlineData("CN=FGT60FTK00000000, O=Fortinet", "", "Fortinet", "FortiGate 60F", DeviceKind.Firewall)]
    [InlineData("Ruijie Gigabit Switch (RG-S2910-24GT4XS-E)", "Ruijie", "Ruijie", "RG-S2910-24GT4XS-E", DeviceKind.Switch)]
    [InlineData("RG-EG105G", "Ruijie", "Ruijie", "RG-EG105G", DeviceKind.Router)]
    [InlineData("TL-SG108E", "TP-Link", "TP-Link", "TL-SG108E", DeviceKind.Switch)]
    [InlineData("GWN7803", "", "Grandstream", "GWN7803", DeviceKind.Switch)]
    [InlineData("VIGI NVR1008H", "TP-Link", "TP-Link", "VIGI NVR1008H", DeviceKind.Recorder)]
    [InlineData("EAP245", "TP-Link", "TP-Link", "EAP245", DeviceKind.AccessPoint)]
    [InlineData("RouterOS RB750Gr3", "MikroTik", "MikroTik", "RB750Gr3", DeviceKind.Router)]
    [InlineData("CRS326-24G-2S+", "MikroTik", "MikroTik", "CRS326-24G-2S+", DeviceKind.Switch)]
    public void Product_codes(string text, string known, string brand, string model, DeviceKind kind) => Assert.Equal((brand, model, kind), Models.Find(text, known));

    [Theory]
    [InlineData("S5750 something", "")]
    [InlineData("C9300", "Hikvision")]
    [InlineData("Login page", "Cisco")]
    public void Codes_that_many_brands_use_need_the_brand(string text, string known) => Assert.Null(Models.Find(text, known));

    [Fact]
    public void Hikvision_answer()
    {
        var told = Discovery.Hikvision("<?xml version=\"1.0\" encoding=\"UTF-8\"?><ProbeMatch><Uuid>1</Uuid><DeviceDescription>DS-7608NI-K2</DeviceDescription></ProbeMatch>"u8.ToArray());
        Assert.Equal(new Told("Hikvision", "DS-7608NI-K2"), told);
        Assert.Equal(new(DeviceKind.Recorder, "Hikvision DS-7608NI-K2"), Fingerprint.Decide(new() { Told = told, WebHead = "login | App-webs/", WebTitle = "login" }));
        Assert.Null(Discovery.Hikvision("<Probe><Types>inquiry</Types></Probe>"u8.ToArray())); // our own question comes back
    }

    [Fact]
    public void Dahua_answer()
    {
        byte[] packet = [.. new byte[32], .. "{\"mac\":\"x\",\"method\":\"client.notifyDevInfo\",\"params\":{\"deviceInfo\":{\"DeviceType\":\"IPC-HDW2431T\",\"MachineName\":\"Door\"}}}\n\0"u8];
        Assert.Equal(new Told("Dahua", "IPC-HDW2431T", "Door"), Discovery.Dahua(packet));
        Assert.Null(Discovery.Dahua("{broken"u8.ToArray()));
        Assert.Null(Discovery.Dahua("{\"params\":[]}"u8.ToArray()));
    }

    private static byte[] Field(byte type, string text) => [type, 0, (byte)text.Length, .. Encoding.ASCII.GetBytes(text)];
    private static byte[] Field2(byte type, string text) => [0, type, 0, (byte)text.Length, .. Encoding.ASCII.GetBytes(text)];

    [Fact]
    public void Ubiquiti_and_mikrotik_answers()
    {
        byte[] unifi = [1, 0, 0, 0, .. Field(0x0B, "Hall"), .. Field(0x0C, "U7PG2")];
        Assert.Equal(new Told("Ubiquiti", "U7PG2", "Hall"), Discovery.Ubiquiti(unifi));
        Assert.Equal(new(DeviceKind.AccessPoint, "Ubiquiti UAP-AC-Pro"), Fingerprint.Decide(new() { Told = Discovery.Ubiquiti(unifi) }));
        Assert.Null(Discovery.Ubiquiti([1, 0, 0, 0])); // our own question

        byte[] router = [0, 0, 0, 0, .. Field2(5, "Office"), .. Field2(8, "MikroTik"), .. Field2(12, "RB4011iGS+")];
        Assert.Equal(new Told("MikroTik", "RB4011iGS+", "Office"), Discovery.MikroTik(router));
        Assert.Null(Discovery.MikroTik([0, 0, 0, 0]));
        for (var n = 0; n < router.Length; n++) { Discovery.MikroTik(router[..n]); Discovery.Ubiquiti(unifi[..Math.Min(n, unifi.Length)]); } // damaged packets do not throw
    }

    [Fact]
    public void Onvif_answer()
    {
        var told = Discovery.Onvif("<e><Scopes>onvif://www.onvif.org/type/video_encoder onvif://www.onvif.org/hardware/IPC-100 onvif://www.onvif.org/name/Example%20Cam</Scopes></e>"u8.ToArray());
        Assert.Equal(new Told("", "IPC-100", "Example Cam"), told);
        Assert.Equal(DeviceKind.Camera, Fingerprint.Decide(new() { Told = told }).Kind);
    }

    [Fact]
    public void Snmp()
    {
        // A question has the same structure as an answer without values.
        Assert.Equal(("", ""), Discovery.SnmpAnswer(Discovery.SnmpQuestion(false)));
        byte[] id = [6, 8, 0x2B, 6, 1, 2, 1, 1, 1, 0];
        byte[] value = [4, 6, .. "Switch"u8];
        byte[] bind = [0x30, (byte)(id.Length + value.Length), .. id, .. value];
        byte[] list = [0x30, (byte)bind.Length, .. bind];
        byte[] pdu = [2, 1, 1, 2, 1, 0, 2, 1, 0, .. list];
        byte[] body = [2, 1, 1, 4, 6, .. "public"u8, 0xA2, (byte)pdu.Length, .. pdu];
        byte[] answer = [0x30, (byte)body.Length, .. body];
        Assert.Equal(("Switch", ""), Discovery.SnmpAnswer(answer));
        for (var n = 0; n < answer.Length; n++) Discovery.SnmpAnswer(answer[..n]);
    }

    [Fact]
    public void Kinds_from_ports_and_makers()
    {
        static Vendor Made(string by) => new(VendorKind.Known, by);
        Assert.Equal(DeviceKind.Printer, Fingerprint.Decide(new() { OpenPorts = [9100, 445] }).Kind);
        Assert.Equal(DeviceKind.Computer, Fingerprint.Decide(new() { OpenPorts = [3389] }).Kind);
        Assert.Equal(DeviceKind.Firewall, Fingerprint.Decide(new() { Vendor = Made("Fortinet, Inc.") }).Kind);
        Assert.Equal(DeviceKind.Switch, Fingerprint.Decide(new() { Vendor = Made("Cisco Systems, Inc"), OpenPorts = [] }).Kind);
        Assert.Equal(new(DeviceKind.Printer, "HP LaserJet M404dn"), Fingerprint.Decide(new() { Vendor = Made("HP Inc."), SnmpDescription = "HP ETHERNET MULTI-ENVIRONMENT", SnmpPrinter = "HP LaserJet M404dn" }));
        Assert.Equal(DeviceKind.Computer, Fingerprint.Decide(new() { SnmpDescription = "Hardware: Intel64 - Software: Windows Version 10.0" }).Kind);
    }
}
