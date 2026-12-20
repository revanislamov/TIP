using System.Text.RegularExpressions;
using Tip.Core.Data;
using Tip.Core.Mac;

namespace Tip.Core.Identify;

/// <summary>Brand and model as far as known. Model is empty when only the kind could be told.</summary>
public sealed record DeviceIdentity(DeviceKind Kind, string Model)
{
    public static DeviceIdentity None { get; } = new(DeviceKind.Unknown, "");
    public bool IsEmpty => Kind == DeviceKind.Unknown && Model.Length == 0;
}

/// <summary>Everything that a device told about itself.</summary>
public sealed record Evidence
{
    public Vendor Vendor { get; init; }
    public string HostName { get; init; } = "";
    public bool IsGateway { get; init; }
    /// <summary>Title, server name, login realm and certificate name of the web page.</summary>
    public string WebHead { get; init; } = "";
    public string WebTitle { get; init; } = "";
    public string WebBody { get; init; } = "";
    public string UpnpType { get; init; } = "";
    public string UpnpMaker { get; init; } = "";
    public string UpnpModel { get; init; } = "";
    /// <summary>Service names such as "_ipp._tcp".</summary>
    public IReadOnlyCollection<string> Services { get; init; } = [];
    public string MdnsModel { get; init; } = "";
    public string MdnsName { get; init; } = "";
    /// <summary>The answer to the search question of the maker.</summary>
    public Told? Told { get; init; }
    /// <summary>The SNMP description of the system and of its first printer.</summary>
    public string SnmpDescription { get; init; } = "";
    public string SnmpPrinter { get; init; } = "";
    /// <summary>Open TCP ports out of <see cref="Fingerprint.Ports"/>.</summary>
    public IReadOnlyCollection<int> OpenPorts { get; init; } = [];
}

/// <summary>Turns evidence into a kind and a model. Has no network code.</summary>
public static partial class Fingerprint
{
    private const int MaxModel = 80;
    private const int Rtsp = 554, Smb = 445, RemoteDesktop = 3389, WinBox = 8291, RawPrint = 9100;
    /// <summary>TCP ports that tell the kind of a device. They are only opened; nothing is sent.</summary>
    public static IReadOnlyList<int> Ports { get; } = [Rtsp, Smb, RemoteDesktop, WinBox, RawPrint];

    // Text on the web page, brand, usual kind. The first match is used.
    private static readonly (string Pattern, string Brand, DeviceKind Kind)[] Brands =
    [
        (@"mikrotik|routeros", "MikroTik", DeviceKind.Router),
        (@"\bunifi\b|ubiquiti|\bairos\b|\bubnt\b", "Ubiquiti", DeviceKind.AccessPoint),
        (@"hikvision|dnvrs-webs|app-webs", "Hikvision", DeviceKind.Camera),
        (@"\bdahua\b", "Dahua", DeviceKind.Camera),
        (@"\baxis (communications|network camera)", "Axis", DeviceKind.Camera),
        (@"ip ?camera|netsurveillance|\bnvr\b|\bdvr\b|\bwebcam\b", "", DeviceKind.Camera),
        (@"laserjet|officejet|deskjet|\bhp http server|\bhp (color|pagewide)", "HP", DeviceKind.Printer),
        (@"\bcanon\b", "Canon", DeviceKind.Printer),
        (@"\bepson\b", "Epson", DeviceKind.Printer),
        (@"\bbrother\b", "Brother", DeviceKind.Printer),
        (@"\bkyocera\b", "Kyocera", DeviceKind.Printer),
        (@"\bxerox\b", "Xerox", DeviceKind.Printer),
        (@"\bricoh\b", "Ricoh", DeviceKind.Printer),
        (@"\bpantum\b", "Pantum", DeviceKind.Printer),
        (@"\bsynology\b|diskstation", "Synology", DeviceKind.Storage),
        (@"\bqnap\b", "QNAP", DeviceKind.Storage),
        (@"\btruenas\b|\bfreenas\b", "TrueNAS", DeviceKind.Storage),
        (@"\bgrandstream\b", "Grandstream", DeviceKind.Voip),
        (@"\byealink\b", "Yealink", DeviceKind.Voip),
        (@"\bkeenetic\b", "Keenetic", DeviceKind.Router),
        (@"\bzyxel\b", "Zyxel", DeviceKind.Router),
        (@"\bnokia\b|alcatel-lucent", "Nokia", DeviceKind.Router),
        (@"\becholife\b|\bhuawei\b|\bhg8\d{3}", "Huawei", DeviceKind.Router),
        (@"\bzte\b|\bzxhn\b", "ZTE", DeviceKind.Router),
        (@"\bfiberhome\b", "FiberHome", DeviceKind.Router),
        (@"tp-?link|\barcher\b|\bomada\b", "TP-Link", DeviceKind.Router),
        (@"\bmercusys\b", "Mercusys", DeviceKind.Router),
        (@"\btenda\b", "Tenda", DeviceKind.Router),
        (@"d-link|\bdir-\d{3}", "D-Link", DeviceKind.Router),
        (@"\basuswrt\b|\brt-a[cx]\d+", "ASUS", DeviceKind.Router),
        (@"\bnetis\b", "Netis", DeviceKind.Router),
        (@"\bcudy\b", "Cudy", DeviceKind.Router),
        (@"\blinksys\b", "Linksys", DeviceKind.Router),
        (@"\bnetgear\b", "NETGEAR", DeviceKind.Router),
        (@"\bopenwrt\b|\bluci\b", "OpenWrt", DeviceKind.Router),
        (@"\bfortinet\b|\bfortigate\b", "Fortinet", DeviceKind.Firewall),
        (@"\bpfsense\b|\bopnsense\b", "pfSense", DeviceKind.Firewall),
        (@"\bruijie\b|\breyee\b", "Ruijie", DeviceKind.Switch),
        (@"\bh3c\b|\bcomware\b", "H3C", DeviceKind.Switch),
        (@"\bjuniper\b|\bjunos\b", "Juniper", DeviceKind.Switch),
        (@"\baruba\b", "Aruba", DeviceKind.AccessPoint),
        (@"\bruckus\b", "Ruckus", DeviceKind.AccessPoint),
        (@"\bcisco\b", "Cisco", DeviceKind.Switch),
        (@"\bwebos\b|\btizen\b|\bchromecast\b", "", DeviceKind.Tv),
        (@"software: windows|\besxi\b|\bproxmox\b|\bidrac\b|\bmicrosoft-iis\b", "", DeviceKind.Computer),
    ];

    // What a company mostly makes. Companies that make everything are not here.
    private static readonly (string Pattern, DeviceKind Kind)[] VendorKinds =
    [
        (@"hikvision|dahua|\baxis comm|\breolink|\buniview|\bezviz|huacheng network|\btiandy|\bvivotek|\bmobotix|milesight|\bbeward|\bhanwha|samsung techwin", DeviceKind.Camera),
        (@"mikrotik|routerboard", DeviceKind.Router),
        (@"fortinet|sonicwall|palo alto|watchguard|sophos", DeviceKind.Firewall),
        (@"\bcisco systems|juniper|\barista|h3c|ruijie|star-net|extreme networks|allied telesis", DeviceKind.Switch),
        (@"tp-link|mercusys|\btenda|d-link|keenetic|zyxel|netgear|mikrotikls", DeviceKind.Router),
        (@"ubiquiti|\bruckus|\baruba|meraki|cambium", DeviceKind.AccessPoint),
        (@"huawei device|xiaomi comm|oppo mobile|vivo mobile|oneplus|realme|honor device|motorola mobility|tecno|infinix|hmd global", DeviceKind.Phone),
        (@"seiko epson|\bcanon\b|brother industries|kyocera|\bxerox|\bricoh|\blexmark|\bpantum|zebra tech|bixolon|star micronics|taiwan semiconductor", DeviceKind.Printer),
        (@"synology|\bqnap", DeviceKind.Storage),
        (@"zkteco|\bsuprema", DeviceKind.AccessControl),
        (@"akuvox|2n telekom|\bcommax", DeviceKind.Intercom),
        (@"american power conv|apc by|cyber ?power sys", DeviceKind.Ups),
        (@"\bajax systems|\bbolid", DeviceKind.Alarm),
        (@"yealink|fanvil|grandstream|\bpolycom|\bsnom", DeviceKind.Voip),
        (@"espressif|\btuya|shelly|sonoff", DeviceKind.SmartHome),
        (@"hisense|\bskyworth|\broku\b", DeviceKind.Tv),
        (@"\bvmware|qemu|virtualbox|pcs systemtechnik|micro-star|gigabyte|asustek|\bdell\b|hewlett packard$|\bhp inc|lcfc|super micro|raspberry|liteon|intel corporate|azurewave", DeviceKind.Computer),
    ];

    private static bool Has(string text, string pattern)
    {
        try { return text.Length > 0 && Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)); }
        catch (RegexMatchTimeoutException) { return false; }
    }

    [GeneratedRegex(@"[\s\p{C}]+")] private static partial Regex Spaces();

    /// <summary>Text from the network is shown in one line without control characters.</summary>
    public static string Clean(string? text)
    {
        var t = Spaces().Replace(text ?? "", " ").Trim();
        return t.Length > MaxModel ? t[..MaxModel].TrimEnd() + "…" : t;
    }

    private static string Join(string brand, string model)
    {
        (brand, model) = (Clean(brand), Clean(model));
        if (brand.Length == 0 || model.Contains(brand, StringComparison.OrdinalIgnoreCase)) return model;
        return model.Length == 0 ? brand : $"{brand} {model}";
    }

    /// <summary>What the maker of the network card mostly makes.</summary>
    public static DeviceKind KindOf(Vendor vendor) =>
        vendor.Kind == VendorKind.Known ? Array.Find(VendorKinds, v => Has(vendor.Name, v.Pattern)).Kind : DeviceKind.Unknown;

    public static DeviceIdentity Decide(Evidence e)
    {
        var host = $"{e.HostName} {e.MdnsName}";
        bool Offers(params string[] names) => names.Any(n => e.Services.Any(s => s.StartsWith(n, StringComparison.OrdinalIgnoreCase)));
        var upnp = $"{e.UpnpMaker} {e.UpnpModel}";
        var web = Array.Find(Brands, b => Has(e.WebHead, b.Pattern) || Has(upnp, b.Pattern) || Has(e.SnmpDescription, b.Pattern));
        var brand = e.Told is { Brand.Length: > 0 } t ? t.Brand : web.Brand is { Length: > 0 } b ? b : e.Vendor.Kind == VendorKind.Known ? e.Vendor.Brand : "";

        if (Has(e.MdnsModel, "iphone|ipad")) return new(DeviceKind.Phone, Join("Apple", e.MdnsModel));
        if (Has(e.MdnsModel, "^i?mac")) return new(DeviceKind.Computer, Join("Apple", e.MdnsModel));
        if (Has(e.MdnsModel, "appletv")) return new(DeviceKind.Tv, Join("Apple", e.MdnsModel));
        // Nokia and Alcatel-Lucent fibre routers do not show the brand, but their login page has this variable.
        if (Has(e.WebBody, @"operatorCheck\s*=") && Has(e.WebHead + e.WebBody, @"\bALCL\b|nokia|GPON Home Gateway"))
            return new(DeviceKind.Router, "Nokia GPON");

        // What the device calls itself.
        var model = e.Told is { Model.Length: > 0 } ? Join(brand, e.Told.Model)
            : upnp.Trim().Length > 0 ? Join(Has(e.UpnpMaker, "^(unknown|manufacturer|none)$") ? "" : Brand.Short(e.UpnpMaker), e.UpnpModel)
            : e.MdnsModel.Length > 0 ? Clean(e.MdnsModel) : Clean(e.SnmpPrinter);

        // A known product code is the best evidence of the kind.
        var code = new[] { model, e.SnmpDescription, e.WebHead }.Select(x => Models.Find(x, brand)).FirstOrDefault(x => x is not null);
        if (code is { } c && (model.Length == 0 || Brand.IsName(model) || e.Told is not null)) model = Join(c.Brand, c.Model);

        // What it offers to others.
        var kind = code?.Kind ?? DeviceKind.Unknown;
        if (kind != DeviceKind.Unknown) { }
        else if (Has(e.UpnpType, "InternetGateway|WANDevice")) kind = DeviceKind.Router;
        else if (Has(e.UpnpType, "WLANAccessPoint|WFADevice")) kind = web.Pattern is not null ? web.Kind : DeviceKind.AccessPoint;
        else if (Has(e.UpnpType, "Printer") || Offers("_ipp", "_printer", "_pdl-datastream")) kind = DeviceKind.Printer;
        else if (Offers("_googlecast", "_androidtvremote") || Has(e.UpnpType, "MediaRenderer|dial")) kind = DeviceKind.Tv;
        else if (Offers("_apple-mobdev", "_companion-link") && !Offers("_smb", "_ssh")) kind = DeviceKind.Phone;
        else if (Offers("_hap", "_miio")) kind = DeviceKind.SmartHome;
        else if (Offers("_rtsp")) kind = DeviceKind.Camera;
        else if (Offers("_workstation")) kind = DeviceKind.Computer;

        if (web.Pattern is not null)
        {
            if (kind == DeviceKind.Unknown) kind = web.Kind;
            var useful = e.WebTitle.Length is > 0 and < 40 && !Has(e.WebTitle, "login|log in|sign in|welcome|index|home|untitled|daxil");
            if (model.Length == 0) model = useful ? Join(web.Brand, e.WebTitle) : web.Brand;
        }

        if (kind == DeviceKind.Unknown)
        {
            if (e.SnmpPrinter.Length > 0 || e.OpenPorts.Contains(RawPrint)) kind = DeviceKind.Printer;
            else if (e.OpenPorts.Contains(WinBox)) kind = DeviceKind.Router;
            else if (Has(host, @"iphone|ipad|android|galaxy|redmi|\bpoco\b|xiaomi|honor|\boppo|\bvivo|realme|\bpixel-")) kind = DeviceKind.Phone;
            else if (Has(host, @"^(desktop|laptop|win|pc)-|macbook|notebook|thinkpad")) kind = DeviceKind.Computer;
            else if (Has(host, @"printer|\bnpi[0-9a-f]{6}")) kind = DeviceKind.Printer;
            else if (KindOf(e.Vendor) is var made and not DeviceKind.Unknown) kind = made;
            else if (e.Told is { Brand: "" } || e.OpenPorts.Contains(Rtsp)) kind = DeviceKind.Camera; // ONVIF and video
            else if (e.OpenPorts.Contains(RemoteDesktop) || e.OpenPorts.Contains(Smb)) kind = DeviceKind.Computer;
            // Phones, and laptops with this setting, use a made-up MAC address so that networks cannot follow them.
            else if (e.Vendor.Kind == VendorKind.Random && !e.IsGateway && e.WebHead.Length == 0) kind = DeviceKind.Phone;
        }
        if (e.IsGateway && kind is (DeviceKind.Unknown or DeviceKind.AccessPoint)) kind = DeviceKind.Router;
        return new DeviceIdentity(kind, model);
    }
}
