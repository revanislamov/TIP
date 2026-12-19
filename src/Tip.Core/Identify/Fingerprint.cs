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
}

/// <summary>Turns evidence into a kind and a model. Has no network code.</summary>
public static partial class Fingerprint
{
    private const int MaxModel = 80;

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
        (@"\bfortinet\b|\bfortigate\b", "Fortinet", DeviceKind.Router),
        (@"\bpfsense\b", "pfSense", DeviceKind.Router),
        (@"\baruba\b", "Aruba", DeviceKind.AccessPoint),
        (@"\bruckus\b", "Ruckus", DeviceKind.AccessPoint),
        (@"\bcisco\b", "Cisco", DeviceKind.Switch),
        (@"\bwebos\b|\btizen\b|\bchromecast\b", "", DeviceKind.Tv),
        (@"\besxi\b|\bproxmox\b|\bidrac\b|\bmicrosoft-iis\b", "", DeviceKind.Computer),
    ];

    // What a company mostly makes. Companies that make everything are not here.
    private static readonly (string Pattern, DeviceKind Kind)[] VendorKinds =
    [
        (@"hikvision|dahua|\baxis comm|\breolink|\buniview|\bezviz", DeviceKind.Camera),
        (@"mikrotik|routerboard", DeviceKind.Router),
        (@"ubiquiti|\bruckus|\baruba", DeviceKind.AccessPoint),
        (@"huawei device|xiaomi comm|oppo mobile|vivo mobile|oneplus|realme|honor device|motorola mobility|tecno|infinix|hmd global", DeviceKind.Phone),
        (@"seiko epson|\bcanon\b|brother industries|kyocera|\bxerox|\bricoh|\blexmark|\bpantum", DeviceKind.Printer),
        (@"synology|\bqnap", DeviceKind.Storage),
        (@"yealink|grandstream|\bpolycom|\bsnom", DeviceKind.Voip),
        (@"espressif|\btuya|shelly|sonoff", DeviceKind.SmartHome),
        (@"hisense|\bskyworth|\broku\b", DeviceKind.Tv),
        (@"\bvmware|qemu|virtualbox|pcs systemtechnik|micro-star|gigabyte|asustek|\bdell\b|liteon|intel corporate|azurewave", DeviceKind.Computer),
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

    public static DeviceIdentity Decide(Evidence e)
    {
        var host = $"{e.HostName} {e.MdnsName}";
        bool Offers(params string[] names) => names.Any(n => e.Services.Any(s => s.StartsWith(n, StringComparison.OrdinalIgnoreCase)));
        var upnp = $"{e.UpnpMaker} {e.UpnpModel}";
        var web = Array.Find(Brands, b => Has(e.WebHead, b.Pattern) || Has(upnp, b.Pattern));

        if (Has(e.MdnsModel, "iphone|ipad")) return new(DeviceKind.Phone, Join("Apple", e.MdnsModel));
        if (Has(e.MdnsModel, "^i?mac")) return new(DeviceKind.Computer, Join("Apple", e.MdnsModel));
        if (Has(e.MdnsModel, "appletv")) return new(DeviceKind.Tv, Join("Apple", e.MdnsModel));
        // Nokia and Alcatel-Lucent fibre routers do not show the brand, but their login page has this variable.
        if (Has(e.WebBody, @"operatorCheck\s*=") && Has(e.WebHead + e.WebBody, @"\bALCL\b|nokia|GPON Home Gateway"))
            return new(DeviceKind.Router, "Nokia GPON");

        // What the device calls itself.
        var model = upnp.Trim().Length > 0 ? Join(Has(e.UpnpMaker, "^(unknown|manufacturer|none)$") ? "" : e.UpnpMaker, e.UpnpModel) : Clean(e.MdnsModel);

        // What it offers to others.
        var kind = DeviceKind.Unknown;
        if (Has(e.UpnpType, "InternetGateway|WANDevice")) kind = DeviceKind.Router;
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
            if (Has(host, @"iphone|ipad|android|galaxy|redmi|\bpoco\b|xiaomi|honor|\boppo|\bvivo|realme|\bpixel-")) kind = DeviceKind.Phone;
            else if (Has(host, @"^(desktop|laptop|win|pc)-|macbook|notebook|thinkpad")) kind = DeviceKind.Computer;
            else if (Has(host, @"printer|\bnpi[0-9a-f]{6}")) kind = DeviceKind.Printer;
            else if (e.Vendor.Kind == VendorKind.Known) kind = Array.Find(VendorKinds, v => Has(e.Vendor.Name, v.Pattern)).Kind;
            // Phones, and laptops with this setting, use a made-up MAC address so that networks cannot follow them.
            else if (e.Vendor.Kind == VendorKind.Random && !e.IsGateway && e.WebHead.Length == 0) kind = DeviceKind.Phone;
        }
        if (e.IsGateway && kind is (DeviceKind.Unknown or DeviceKind.AccessPoint)) kind = DeviceKind.Router;
        return new DeviceIdentity(kind, model);
    }
}
