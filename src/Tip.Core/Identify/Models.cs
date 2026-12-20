using System.Text.RegularExpressions;
using Tip.Core.Data;

namespace Tip.Core.Identify;

/// <summary>Recognises product codes in text, for example "DS-7608NI-K2".</summary>
public static partial class Models
{
    /// <param name="Sure">The code belongs to one brand only. Others count only when the brand is already known.</param>
    private sealed record Family(string Brand, Regex Code, DeviceKind Kind, bool Sure);

    private static Family F(string brand, string code, DeviceKind kind, bool sure = true) =>
        new(brand, new Regex($@"(?<![\w-])(?:{code})[\w./+-]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)), kind, sure);

    // Special families come before general ones.
    private static readonly Family[] Families =
    [
        F("Hikvision", @"i?DS-2(CD|DE|DF|DP|CV|TD|TA|XE|XS|DY|SE|PT)", DeviceKind.Camera), F("Hikvision", @"i?DS-\d{4}H[GQUT]HI", DeviceKind.Dvr), F("Hikvision", @"i?DS-(7|8|9)\d{2}", DeviceKind.Recorder), F("Hikvision", @"i?DS-[EH]\d{2}", DeviceKind.Recorder),
        F("Hikvision", @"DS-K1T(3[234]\d|6\d\d|9\d\d)|DS-K1A34\d|DS-K56\d\d", DeviceKind.FaceTerminal), F("Hikvision", @"DS-K[VHDBM]\d", DeviceKind.Intercom), F("Hikvision", @"DS-P[WH]A", DeviceKind.Alarm), F("Hikvision", @"DS-D5\d", DeviceKind.Tv),
        F("Hikvision", @"DS-K", DeviceKind.AccessControl), F("Hikvision", @"DS-3(E|T)", DeviceKind.Switch), F("Hikvision", @"DS-3WF|DS-3WAP", DeviceKind.AccessPoint), F("Hikvision", @"DS-3WR", DeviceKind.Router), F("Hikvision", @"DS-A[78]\d", DeviceKind.Storage),
        F("HiLook", @"IPC-[BTDPC]\d{3}H", DeviceKind.Camera), F("HiLook", @"(NVR|DVR)-\d{3}", DeviceKind.Recorder),
        F("Dahua", @"(DHI?-)?(ASI[3678]\d{3}|ASA3\d{3})", DeviceKind.FaceTerminal), F("Dahua", @"(DHI?-)?(ASI|ASA|ASC)\d{4}", DeviceKind.AccessControl), F("Dahua", @"(DHI?-)?VT[OHS]\d{4}", DeviceKind.Intercom), F("Dahua", @"(DHI?-)?ARC\d{4}", DeviceKind.Alarm), F("Dahua", @"DHI?-LM\d|DHL-?\d", DeviceKind.Tv),
        F("Dahua", @"(DH-|DHI-)?(IPC-H|SD\d|ITC\d|TPC-)", DeviceKind.Camera), F("Dahua", @"(DH-|DHI-)?(XVR|HCVR|DVR)\d", DeviceKind.Dvr), F("Dahua", @"(DH-|DHI-)?NVR\d", DeviceKind.Recorder), F("Dahua", @"(DH-)?PFS\d", DeviceKind.Switch),
        F("Imou", @"DB\d", DeviceKind.Intercom, false), F("Imou", @"NVR\d", DeviceKind.Recorder, false), F("Imou", @"IPC-", DeviceKind.Camera, false),
        F("ZKTeco", @"SpeedFace|ProFace|SenseFace|FaceDepot|uFace|MultiBio", DeviceKind.FaceTerminal), F("ZKTeco", @"Horus|MB(160|360|460|560)", DeviceKind.FaceTerminal, false), F("ZKTeco", @"inBio ?\d|iClock ?\d", DeviceKind.AccessControl), F("ZKTeco", @"C3-\d|SF\d{3}|MA300|F18|F22|K\d0", DeviceKind.AccessControl, false),
        F("Suprema", @"FSF2-|FS2-|BS3-", DeviceKind.FaceTerminal, false), F("Suprema", @"BS2A?-|BSL2-|BE[WP]2-|XPD2-|XS2-|CS-40", DeviceKind.AccessControl, false),
        F("Akuvox", @"A05", DeviceKind.FaceTerminal, false), F("Akuvox", @"A0\d", DeviceKind.AccessControl, false), F("Akuvox", @"X91\d|R2\d|E1\d|C31\d|S56\d|IT8\d", DeviceKind.Intercom, false),
        F("Axis", @"(AXIS )?A8\d{3}", DeviceKind.Intercom, false), F("Axis", @"(AXIS )?A[149]\d{3}", DeviceKind.AccessControl, false), F("Axis", @"(AXIS )?S\d{4}", DeviceKind.Recorder, false), F("Axis", @"(AXIS )?[PMQF]\d{4}", DeviceKind.Camera, false),
        F("EZVIZ", @"CS-(DB|DP|HP)\d", DeviceKind.Intercom), F("EZVIZ", @"CS-X\d", DeviceKind.Recorder), F("EZVIZ", @"CS-(C|H|BC|EB|CB|HB|LC)\d", DeviceKind.Camera),
        F("Tiandy", @"TC-R\d", DeviceKind.Recorder, false), F("Tiandy", @"TC-(C|H|A|NC)\d", DeviceKind.Camera, false), F("Reolink", @"RLN\d", DeviceKind.Recorder), F("Reolink", @"Reolink Video Doorbell", DeviceKind.Intercom), F("Reolink", @"RLC-\d", DeviceKind.Camera),
        F("Hanwha", @"[XQPAL]RN-\d|HRX-\d", DeviceKind.Recorder, false), F("Hanwha", @"TID-\d", DeviceKind.Intercom, false), F("Hanwha", @"[XQPLAT]N[OVDPMFB]-\w", DeviceKind.Camera, false),
        F("Uniview", @"OET-\d", DeviceKind.FaceTerminal), F("Uniview", @"OEP-\d", DeviceKind.AccessControl),
        F("Uniview", @"IPC\d{3,4}[A-Z]", DeviceKind.Camera, false), F("Uniview", @"NVR\d{3}-", DeviceKind.Recorder, false),
        F("Ubiquiti", @"USW|USL|USXG|USF5P|US-?\d+|USMINI|ES-\d+|EP-S", DeviceKind.Switch, false), F("Ubiquiti", @"UDM|UDR|UDW|UCG|UXG|USG|UGW|EFG|ER-\w|ER(Lite|PoE|Pro)|EP-R|UX(?!\w)", DeviceKind.Router, false),
        F("Ubiquiti", @"UA-Intercom|UVC-G\d-Doorbell", DeviceKind.Intercom, false), F("Ubiquiti", @"UA-", DeviceKind.AccessControl, false),
        F("Ubiquiti", @"UVC|UVP", DeviceKind.Camera, false), F("Ubiquiti", @"UNVR|ENVR|UCK", DeviceKind.Recorder, false),
        F("Ubiquiti", @"UAP|U[67]-|U[67][A-Z]|UAL6|UALR6|UAP6|U[67] |NanoStation|NanoBeam|LiteBeam|PowerBeam|Rocket|LiteAP|airCube|NSM\d|NS-5AC|LocoM\d|NBE-|PBE-|LBE-|LAP-|RP-5AC|BZ2|U2[A-Z]|UFLHD|UBB|AF-?\d|LTU-", DeviceKind.AccessPoint, false),
        F("Aruba", @"AP-\d{3}|IAP-\d{3}|AP\d{2}(?=\D|$)", DeviceKind.AccessPoint, false), F("Aruba", @"JL\d{3}A|29[23]0[FM]|25[34]0|6[0-4]00|CX ?\d{4}|S[01]\w\d{2}A", DeviceKind.Switch, false),
        F("Cisco Meraki", @"MR\d{2}|CW9\d{3}", DeviceKind.AccessPoint, false), F("Cisco Meraki", @"MS\d{3}", DeviceKind.Switch, false), F("Cisco Meraki", @"MX\d{2,3}|Z[134]C?(?!\w)", DeviceKind.Firewall, false), F("Cisco Meraki", @"MV\d{1,2}", DeviceKind.Camera, false),
        F("Cisco", @"AIR-|C91\d{2}|CBW\d{3}|WAP\d{3}", DeviceKind.AccessPoint, false), F("Cisco", @"ASA\d{4}|FPR-?\d{4}|CSF\d{3,4}", DeviceKind.Firewall, false), F("Cisco", @"CP-\d{4}|SPA\d{3}|ATA19\d", DeviceKind.Voip, false),
        F("Cisco", @"ISR|ASR|C8[0-9]{2}(?!\d)|C11\d{2}|C19\d{2}|C28\d{2}|C29[0-5]1|C3[89][24]5|C8[2-5]00|RV\d{3}", DeviceKind.Router, false), F("Cisco", @"WS-C|C(2960|3560|3650|3750|3850|9[2-6]\d{2}|1[02]00)|Catalyst|CBS\d{3}|S[GF]\d{3}|N[3579]K|IE-\d{4}", DeviceKind.Switch, false),
        F("Fortinet", @"FortiGate|FortiWiFi|FGT?-?\d{2,4}[A-Z]", DeviceKind.Firewall), F("Fortinet", @"FortiAP|FAP-?\d{2,3}", DeviceKind.AccessPoint), F("Fortinet", @"FortiSwitch|FS-?\d{3}[A-Z]", DeviceKind.Switch, false),
        F("Ruijie", @"RG-(R?AP|WS-AP)|R?AP\d{3,4}", DeviceKind.AccessPoint, false), F("Ruijie", @"RG-(EG|RSR|NBR|EW)|EG\d{3}|EW\d{4}", DeviceKind.Router, false), F("Ruijie", @"RG-WALL", DeviceKind.Firewall, false), F("Ruijie", @"RG-(ES|NBS|S|CS|N)\d|(ES|NBS|S)\d{3,4}", DeviceKind.Switch, false),
        F("TP-Link", @"EAP\d{3}|CPE\d{3}|WBS\d{3}|TL-WA\d|RE\d{3}", DeviceKind.AccessPoint), F("TP-Link", @"TL-S[GLFX]\d|T[12]\d{3}G|SG\d{4}|SX\d{4}", DeviceKind.Switch, false), F("TP-Link", @"VIGI NVR", DeviceKind.Recorder), F("TP-Link", @"VIGI C\d|Tapo C\d", DeviceKind.Camera), F("TP-Link", @"Tapo D\d", DeviceKind.Intercom), F("TP-Link", @"Tapo [PLHST]\d", DeviceKind.SmartHome),
        F("TP-Link", @"Archer|TL-W[RD]\d|TL-MR\d|TL-R\d|ER\d{3,4}|Deco|XE?\d{3}v", DeviceKind.Router, false),
        F("MikroTik", @"CRS\d|CSS\d", DeviceKind.Switch), F("MikroTik", @"[cwm]AP|Groove|OmniTIK|mANTBox|Audience|RBcAP|RBwAP|RBSXT|RBLHG|SXT|LHG", DeviceKind.AccessPoint, false), F("MikroTik", @"RB\d|CCR\d|hAP|hEX|CHR|L009|Chateau|E50UG|RouterBOARD", DeviceKind.Router, false),
        F("Huawei", @"AirEngine|AP\d{4}", DeviceKind.AccessPoint, false), F("Huawei", @"S\d{4}|CE\d{4}", DeviceKind.Switch, false), F("Huawei", @"USG\d{4}", DeviceKind.Firewall, false), F("Huawei", @"AR\d{3,4}|HG\d|EG8|NE\d{2}", DeviceKind.Router, false),
        F("Zyxel", @"NWA|WAX|WAC", DeviceKind.AccessPoint, false), F("Zyxel", @"GS\d{4}|XGS\d|XS\d{4}", DeviceKind.Switch, false), F("Zyxel", @"USG|ATP\d|ZyWALL", DeviceKind.Firewall, false),
        F("D-Link", @"DAP-", DeviceKind.AccessPoint), F("D-Link", @"DGS-|DES-|DXS-", DeviceKind.Switch), F("D-Link", @"DCS-", DeviceKind.Camera), F("D-Link", @"DNR-", DeviceKind.Recorder), F("D-Link", @"DIR-|DSR-|DWR-", DeviceKind.Router),
        F("NETGEAR", @"WAX\d|WAC\d", DeviceKind.AccessPoint, false), F("NETGEAR", @"GS\d{3}|XS\d{3}|M4\d{3}", DeviceKind.Switch, false), F("Juniper", @"SRX\d", DeviceKind.Firewall), F("Juniper", @"EX\d{4}|QFX\d", DeviceKind.Switch, false), F("Juniper", @"MX\d{1,5}", DeviceKind.Router, false),
        F("Ruckus", @"ICX ?\d{4}", DeviceKind.Switch), F("Ruckus", @"ZoneFlex|ZF\d{4}|[RTH]\d{3}", DeviceKind.AccessPoint, false),
        F("Grandstream", @"GWN76\d{2}", DeviceKind.AccessPoint), F("Grandstream", @"GWN7[78]\d{2}", DeviceKind.Switch), F("Grandstream", @"GDS37\d{2}", DeviceKind.Intercom), F("Grandstream", @"GXV36\d{2}", DeviceKind.Camera), F("Grandstream", @"GWN70\d{2}", DeviceKind.Router), F("Grandstream", @"G[RXS][PVC]\d|HT8\d|UCM\d|DP7\d", DeviceKind.Voip), F("Yealink", @"SIP-[TWC]P?\d|W\d{2}[BP]", DeviceKind.Voip, false),
        F("HP", @"(Color )?(LaserJet|OfficeJet|DeskJet|PageWide|DesignJet)( (Pro|MFP|Managed|Enterprise|flow|Flow|Tank|Smart))*( [A-Z]*\d\w*)?", DeviceKind.Printer), F("HP", @"ProCurve|OfficeConnect|J[89]\d{3}A", DeviceKind.Switch, false),
        F("Tenda", @"TE[GF]\d{4}", DeviceKind.Switch), F("Tenda", @"C[PTH]\d|RH\d", DeviceKind.Camera, false), F("Tenda", @"(AC|RX|TX)\d", DeviceKind.Router, false), F("Mercusys", @"MS1\d\d", DeviceKind.Switch, false), F("Mercusys", @"Halo|MR\d\dX|MW\d{3}", DeviceKind.Router, false),
        F("APC", @"AP96\d\d|S(MT|RT|MX|MC|URT|UA)\d{3}|B[KRX]\d{3}", DeviceKind.Ups, false),
        F("Zebra", @"Z[DTQ]\d{3}|G[KX]4\d\d|ZP\d{3}", DeviceKind.Printer, false), F("TSC", @"TTP-\d|T[EA]\d{3}|M[HB]\d{3}", DeviceKind.Printer, false), F("Epson", @"TM-[TUPLM]\d\d", DeviceKind.Printer), F("Bixolon", @"S[RP]P-\w", DeviceKind.Printer), F("Star Micronics", @"TSP\d{3}", DeviceKind.Printer), F("Xprinter", @"XP-[QNCT]?\d{2,3}", DeviceKind.Printer),
        F("Synology", @"(NVR|DVA)\d{3,4}", DeviceKind.Recorder, false), F("Synology", @"RT\d{4}|MR2200|WRX560", DeviceKind.Router, false), F("Synology", @"[BT]C500", DeviceKind.Camera, false), F("Synology", @"DS\d{3,4}|RS\d{3,4}|DiskStation", DeviceKind.Storage, false), F("QNAP", @"T[SVB]S?-\w*\d", DeviceKind.Storage, false),
    ];

    // Internal codes of UniFi devices and the names on the box.
    private static readonly Dictionary<string, string> UniFi = new(StringComparer.OrdinalIgnoreCase)
    {
        ["U7PG2"] = "UAP-AC-Pro", ["U7LT"] = "UAP-AC-Lite", ["U7LR"] = "UAP-AC-LR", ["U7HD"] = "UAP-AC-HD", ["U7NHD"] = "UAP-nanoHD",
        ["UAL6"] = "U6-Lite", ["UAP6MP"] = "U6-Pro", ["UALR6v2"] = "U6-LR", ["UDMPRO"] = "UDM-Pro",
    };

    // The serial number of a FortiGate starts with its model: FGT60F..., FG100F...
    [GeneratedRegex(@"(?<!\w)FGT?(\d{2,4}[A-Z])\w{6,}", RegexOptions.IgnoreCase)] private static partial Regex FortiSerial();

    /// <summary>The first product code in the text.</summary>
    /// <param name="brand">The brand when it is known from another source, otherwise empty.</param>
    public static (string Brand, string Model, DeviceKind Kind)? Find(string text, string brand)
    {
        if (text.Length == 0) return null;
        if (FortiSerial().Match(text) is { Success: true } s) return ("Fortinet", $"FortiGate {s.Groups[1].Value.ToUpperInvariant()}", DeviceKind.Firewall);
        // HPE sells Aruba switches, so both names can be on one device.
        bool Same(Family f) => f.Brand.Equals(brand, StringComparison.OrdinalIgnoreCase) || (f.Brand == "Aruba" && brand == "HPE");
        foreach (var f in Families.Where(Same).Concat(Families.Where(f => f.Sure)))
        {
            try
            {
                if (f.Code.Match(text) is not { Success: true } m) continue;
                var code = m.Value.TrimEnd('.', '-', '/', ' ');
                return (f.Brand, UniFi.GetValueOrDefault(code, code), f.Kind);
            }
            catch (RegexMatchTimeoutException) { }
        }
        return null;
    }
}
