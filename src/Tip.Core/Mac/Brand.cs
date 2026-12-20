using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tip.Core.Mac;

/// <summary>
/// Turns the legal name of a company into the name that people know: "Hangzhou Hikvision Digital
/// Technology Co.,Ltd." gives "Hikvision".
/// </summary>
public static partial class Brand
{
    // Start of a word in the legal name, brand. The first match is used.
    private static readonly (string Word, string Name)[] Known =
    [
        // Network equipment
        ("samsung techwin", "Hanwha"), ("huacheng network", "Imou"), ("tiandy", "Tiandy"), ("vivotek", "Vivotek"), ("mobotix", "Mobotix"), ("milesight", "Milesight"), ("beward", "Beward"), ("suprema", "Suprema"), ("akuvox", "Akuvox"), ("2n telekomunikace", "2N"), ("commax", "Commax"), ("ajax systems", "Ajax"), ("bolid", "Bolid"),
        ("hikvision", "Hikvision"), ("ezviz", "EZVIZ"), ("dahua", "Dahua"), ("uniview", "Uniview"), ("axis communications", "Axis"), ("reolink", "Reolink"), ("hanwha", "Hanwha"),
        ("routerboard", "MikroTik"), ("mikrotik", "MikroTik"), ("ubiquiti", "Ubiquiti"), ("aruba", "Aruba"), ("meraki", "Cisco Meraki"), ("cisco-linksys", "Linksys"), ("linksys", "Linksys"), ("cisco", "Cisco"),
        ("fortinet", "Fortinet"), ("ruijie", "Ruijie"), ("fujian star-net", "Ruijie"), ("tp-link", "TP-Link"), ("tplink", "TP-Link"), ("mercusys", "Mercusys"), ("tenda", "Tenda"), ("d-link", "D-Link"), ("zyxel", "Zyxel"),
        ("netgear", "NETGEAR"), ("keenetic", "Keenetic"), ("juniper", "Juniper"), ("ruckus", "Ruckus"), ("arista", "Arista"), ("extreme networks", "Extreme Networks"), ("h3c", "H3C"), ("palo alto", "Palo Alto"),
        ("sophos", "Sophos"), ("sonicwall", "SonicWall"), ("watchguard", "WatchGuard"), ("check point", "Check Point"), ("cambium", "Cambium"), ("allied telesis", "Allied Telesis"), ("edgecore", "Edgecore"), ("eltex", "Eltex"),
        ("buffalo", "Buffalo"), ("cudy", "Cudy"), ("netis", "Netis"), ("eero", "eero"), ("commscope", "CommScope"), ("arris", "ARRIS"), ("sagemcom", "Sagemcom"), ("sercomm", "Sercomm"), ("avm audiovisuelles", "AVM FRITZ!"),
        ("huawei", "Huawei"), ("zte", "ZTE"), ("fiberhome", "FiberHome"), ("nokia", "Nokia"), ("alcatel", "Alcatel-Lucent"), ("ericsson", "Ericsson"), ("mellanox", "Mellanox"),
        // Computers, phones, printers and others
        ("hewlett packard enterprise", "HPE"), ("hewlett", "HP"), ("hp inc", "HP"), ("dell", "Dell"), ("lenovo", "Lenovo"), ("lcfc", "Lenovo"), ("asustek", "ASUS"), ("acer", "Acer"), ("micro-star", "MSI"), ("giga-byte", "Gigabyte"),
        ("apple", "Apple"), ("samsung", "Samsung"), ("xiaomi", "Xiaomi"), ("oppo", "OPPO"), ("vivo mobile", "vivo"), ("realme", "realme"), ("oneplus", "OnePlus"), ("honor device", "Honor"), ("motorola", "Motorola"), ("google", "Google"),
        ("tecno", "TECNO"), ("infinix", "Infinix"), ("itel mobile", "itel"), ("hmd global", "Nokia"), ("microsoft", "Microsoft"), ("intel", "Intel"), ("realtek", "Realtek"), ("broadcom", "Broadcom"), ("qualcomm", "Qualcomm"),
        ("vmware", "VMware"), ("pcs systemtechnik", "VirtualBox"), ("super micro", "Supermicro"), ("raspberry", "Raspberry Pi"), ("amazon", "Amazon"), ("sony", "Sony"), ("lg electronics", "LG"), ("lg innotek", "LG"),
        ("canon", "Canon"), ("seiko epson", "Epson"), ("brother industries", "Brother"), ("kyocera", "Kyocera"), ("xerox", "Xerox"), ("ricoh", "Ricoh"), ("lexmark", "Lexmark"), ("pantum", "Pantum"), ("konica", "Konica Minolta"),
        ("sharp", "Sharp"), ("toshiba", "Toshiba"), ("oki electric", "OKI"), ("zebra", "Zebra"), ("synology", "Synology"), ("qnap", "QNAP"), ("western digital", "Western Digital"),
        ("yealink", "Yealink"), ("grandstream", "Grandstream"), ("polycom", "Polycom"), ("snom", "snom"), ("avaya", "Avaya"), ("fanvil", "Fanvil"), ("espressif", "Espressif"), ("tuya", "Tuya"), ("shelly", "Shelly"), ("sonoff", "Sonoff"),
        ("hisense", "Hisense"), ("skyworth", "Skyworth"), ("tct mobile", "TCL"), ("nintendo", "Nintendo"), ("azurewave", "AzureWave"), ("liteon", "Liteon"), ("hon hai", "Foxconn"), ("schneider", "Schneider"), ("siemens", "Siemens"),
        ("zkteco", "ZKTeco"), ("american power conversion", "APC"), ("eaton", "Eaton"), ("apc by", "APC"), ("cyber power", "CyberPower"), ("cyberpower", "CyberPower"), ("bixolon", "Bixolon"), ("star micronics", "Star Micronics"), ("taiwan semiconductor co", "TSC"), ("sunmi", "Sunmi"), ("pax computer", "PAX"), ("ingenico", "Ingenico"), ("verifone", "Verifone"), ("posiflex", "Posiflex"), ("robert bosch", "Bosch"), ("bosch security", "Bosch"), ("honeywell", "Honeywell"),
    ];

    private static readonly HashSet<string> Names = new(Known.Select(k => k.Name), StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);

    [GeneratedRegex(@"\([^)]*\)|[,，].*$|\s(co|ltd|limited|inc|corp|corporation|company|gmbh|llc|s\.?a|s\.?r\.?l|b\.?v|a/?s|ab|ag|oy|pte|pty|plc)\b.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Legal();
    [GeneratedRegex(@"^(the|shen ?zhen|guang ?dong|guang ?zhou|hang ?zhou|zhe ?jiang|shang ?hai|bei ?jing|si ?chuan|cheng ?du|dong ?guan|nan ?jing|su ?zhou|hui ?zhou|zhu ?hai|xia ?men|fu ?jian|jiang ?su|wu ?han|chong ?qing|tai ?cang)\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Place();
    [GeneratedRegex(@"(\s(technolog(y|ies)|electronics?|communications?|networks?|digital|systems?|international|industr(y|ies|ial)|telecom(munications?)?|information|intelligent|group|holdings?|development|science|and|&))+$", RegexOptions.IgnoreCase)]
    private static partial Regex Filler();

    /// <summary>True for a brand without a model.</summary>
    public static bool IsName(string text) => Names.Contains(text);

    public static string Short(string? legalName)
    {
        if (string.IsNullOrWhiteSpace(legalName)) return "";
        return Cache.GetOrAdd(legalName.Trim(), Make);
    }

    private static string Make(string name)
    {
        // The owner of the prefix asked IEEE not to publish the name.
        if (name.Equals("private", StringComparison.OrdinalIgnoreCase)) return "";
        foreach (var (word, brand) in Known)
            if (StartsWord(name, word)) return brand;

        var s = Legal().Replace(name, "").Trim();
        s = Place().Replace(s, "");
        var core = Filler().Replace(s, "").Trim(' ', '.', ',', '-');
        if (core.Length < 2) core = s.Trim();
        if (core.Length == 0) return name;
        // "EXAMPLE DEVICES" is easier to read as "Example Devices"; short names such as "IBM" stay.
        return string.Join(' ', core.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w =>
            w.Length > 4 && w.All(c => !char.IsLower(c)) ? w[0] + w[1..].ToLower(CultureInfo.InvariantCulture) : w));
    }

    private static bool StartsWord(string text, string word)
    {
        for (var i = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); i >= 0; i = text.IndexOf(word, i + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = i + word.Length;
            // A short word must be complete, so that "Intelbras" is not Intel.
            if ((i == 0 || !char.IsLetterOrDigit(text[i - 1])) && (word.Length > 7 || end == text.Length || !char.IsLetter(text[end]))) return true;
        }
        return false;
    }
}
