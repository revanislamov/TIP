using System.Globalization;
using Tip.Core.Net;

namespace Tip.Core.Nmap;

/// <summary>One choice in the interface. The text is in the language files under "Nmap.{Id}".</summary>
/// <param name="Raw">Needs raw packets.</param>
public sealed record NmapOption(string Id, string[] Arguments, bool Raw = false);

/// <summary>What the user chose, by option id. Unknown ids are ignored.</summary>
public sealed record NmapSettings
{
    public string Scan { get; init; } = "ScanAuto";
    public string Ports { get; init; } = "PortsCommon";
    public string CustomPorts { get; init; } = "";
    public string Discovery { get; init; } = "FindAuto";
    public string Speed { get; init; } = "SpeedFast";
    public IReadOnlySet<string> Extras { get; init; } = new HashSet<string>();
    public IReadOnlySet<string> Scripts { get; init; } = new HashSet<string>();
}

public static class NmapCatalog
{
    public static readonly NmapOption[] Scans =
    [
        new("ScanAuto", []),
        new("ScanPing", ["-sn"]),
        new("ScanConnect", ["-sT"]),
        new("ScanSyn", ["-sS"], true),
        new("ScanUdp", ["-sU"], true),
        new("ScanTcpUdp", ["-sS", "-sU"], true),
        new("ScanAck", ["-sA"], true),
        new("ScanWindow", ["-sW"], true),
        new("ScanFin", ["-sF"], true),
        new("ScanNull", ["-sN"], true),
        new("ScanXmas", ["-sX"], true),
        new("ScanProtocol", ["-sO"], true),
        new("ScanList", ["-sL"]),
    ];

    public static readonly NmapOption[] Ports =
    [
        new("PortsFast", ["-F"]),
        new("PortsCommon", []),
        new("PortsTop5000", ["--top-ports", "5000"]),
        new("PortsAll", ["-p", "1-65535"]),
        new("PortsWeb", ["-p", "80,81,443,591,3000,5000,8000,8008,8080,8081,8088,8443,8888,9000,9090,9443"]),
        new("PortsRemote", ["-p", "22,23,992,2222,3389,4899,5800,5900-5903,5938,5985,5986,8291,8728,8729"]),
        new("PortsFiles", ["-p", "20,21,69,111,135,137-139,445,548,873,2049,5000,5001"]),
        new("PortsPrinters", ["-p", "80,443,515,631,9100-9103"]),
        new("PortsCameras", ["-p", "80,443,554,1935,8000,8080,8554,8899,34567,37777"]),
        new("PortsDatabases", ["-p", "1433,1521,3050,3306,5432,6379,9200,11211,27017"]),
        new("PortsCustom", []),
    ];

    public static readonly NmapOption[] Discovery =
    [
        new("FindAuto", []),
        new("FindSkip", ["-Pn"]),
        new("FindArp", ["-PR"], true),
        new("FindPing", ["-PE"], true),
        new("FindTcp", ["-PS22,80,443,3389,8080"]),
        new("FindUdp", ["-PU53,161,40125"], true),
    ];

    public static readonly NmapOption[] Speeds =
    [
        new("SpeedSlow", ["-T2"]),
        new("SpeedNormal", ["-T3"]),
        new("SpeedFast", ["-T4"]),
        new("SpeedMax", ["-T5"]),
    ];

    public static readonly NmapOption[] Extras =
    [
        new("Services", ["-sV"]),
        new("ServicesDeep", ["-sV", "--version-all"]),
        new("Os", ["-O"], true),
        new("OsGuess", ["-O", "--osscan-guess"], true),
        new("Route", ["--traceroute"], true),
        new("OpenOnly", ["--open"]),
        new("NoNames", ["-n"]),
        new("AllNames", ["-R"]),
        new("NoRetry", ["--max-retries", "1"]),
        new("HostLimit", ["--host-timeout", "5m"]),
    ];

    /// <summary>Script sets. Scripts that guess passwords, attack or overload a device are never selected.</summary>
    public static readonly NmapOption[] Scripts =
    [
        new("ScriptDefault", ["default"]),
        new("ScriptSafe", ["safe and not broadcast and not external"]),
        new("ScriptDiscovery", ["discovery and not (broadcast or external or brute or dos or intrusive)"]),
        new("ScriptVuln", ["vuln and not (dos or brute or exploit or external)"]),
        new("ScriptAuth", ["auth and not (brute or dos)"]),
        new("ScriptWeb", ["http-title", "http-server-header", "http-headers", "http-methods", "http-favicon"]),
        new("ScriptTls", ["ssl-cert", "ssl-enum-ciphers"]),
        new("ScriptSsh", ["ssh-hostkey", "ssh2-enum-algos"]),
        new("ScriptWindows", ["nbstat", "smb-os-discovery", "smb-protocols", "smb-security-mode", "smb2-security-mode", "smb2-time"]),
        new("ScriptSnmp", ["snmp-info", "snmp-sysdescr", "snmp-interfaces"]),
        new("ScriptCamera", ["rtsp-methods"]),
        new("ScriptDns", ["dns-recursion", "dns-nsid"]),
    ];

    /// <summary>Ready sets of options, in the order of the interface.</summary>
    public static readonly (string Id, NmapSettings Settings)[] Profiles =
    [
        ("Quick", new() { Ports = "PortsFast" }),
        ("Alive", new() { Scan = "ScanPing" }),
        ("Ports", new()),
        ("AllPorts", new() { Ports = "PortsAll" }),
        ("ProfileServices", new() { Extras = Set("Services") }),
        ("OperatingSystem", new() { Extras = Set("OsGuess") }),
        ("Deep", new() { Extras = Set("Services", "OsGuess", "Route"), Scripts = Set("ScriptDefault") }),
        ("ProfileUdp", new() { Scan = "ScanUdp", Ports = "PortsFast" }),
        ("ProfileWeb", new() { Ports = "PortsWeb", Extras = Set("Services"), Scripts = Set("ScriptWeb", "ScriptTls") }),
        ("ProfileWindows", new() { Ports = "PortsFiles", Scripts = Set("ScriptWindows") }),
        ("ProfileCameras", new() { Ports = "PortsCameras", Extras = Set("Services"), Scripts = Set("ScriptWeb", "ScriptCamera") }),
        ("ProfilePrinters", new() { Ports = "PortsPrinters", Extras = Set("Services"), Scripts = Set("ScriptWeb") }),
        ("ProfileVuln", new() { Extras = Set("Services"), Scripts = Set("ScriptVuln") }),
    ];

    private static HashSet<string> Set(params string[] ids) => [.. ids];
}

public static class NmapArguments
{
    // These scans do not look at ports, and nmap refuses port options together with them.
    private static readonly string[] WithoutPorts = ["ScanPing", "ScanList", "ScanProtocol"];
    private static readonly string[] NeedPorts = ["Services", "ServicesDeep", "Os", "OsGuess", "OpenOnly"];

    private static NmapOption? Find(NmapOption[] options, string id) => Array.Find(options, o => o.Id == id);

    public static bool HasPorts(NmapSettings s) => !WithoutPorts.Contains(s.Scan);

    private static IEnumerable<NmapOption> Chosen(NmapSettings s)
    {
        if (Find(NmapCatalog.Scans, s.Scan) is { } scan) yield return scan;
        if (HasPorts(s) && Find(NmapCatalog.Ports, s.Ports) is { } ports) yield return ports;
        if (s.Scan != "ScanList" && Find(NmapCatalog.Discovery, s.Discovery) is { } find) yield return find;
        if (Find(NmapCatalog.Speeds, s.Speed) is { } speed) yield return speed;
        foreach (var e in NmapCatalog.Extras)
            if (s.Extras.Contains(e.Id) && (HasPorts(s) || !NeedPorts.Contains(e.Id)) && !(s.Scan == "ScanList" && e.Id == "Route")) yield return e;
    }

    public static bool NeedsRawPackets(NmapSettings s) => Chosen(s).Any(o => o.Raw);

    /// <summary>"22, 80, 8000-8100" without spaces, or null when a number is wrong. Only digits, commas and hyphens can come out.</summary>
    public static string? ParsePorts(string? text)
    {
        var parts = (text ?? "").Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>();
        foreach (var part in parts)
        {
            var ends = part.Split('-');
            if (ends.Length > 2) return null;
            var numbers = new int[ends.Length];
            for (var i = 0; i < ends.Length; i++)
                if (!int.TryParse(ends[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) || numbers[i] is < 1 or > 65535) return null;
            if (numbers[^1] < numbers[0]) return null;
            result.Add(string.Join('-', numbers.Select(n => n.ToString(CultureInfo.InvariantCulture))));
        }
        return result.Count == 0 ? null : string.Join(',', result);
    }

    public static IReadOnlyList<string> Build(NmapSettings s, IpRange range)
    {
        var args = new List<string>();
        foreach (var option in Chosen(s)) // "deep" versions of an option start with the plain one
            args.AddRange(option.Arguments.SkipWhile(args.Contains));
        if (HasPorts(s))
        {
            if (s.Ports == "PortsCustom") args.AddRange(["-p", ParsePorts(s.CustomPorts) ?? throw new ArgumentException("The port list is not valid.", nameof(s))]);
            var scripts = NmapCatalog.Scripts.Where(o => s.Scripts.Contains(o.Id)).SelectMany(o => o.Arguments).ToList();
            if (scripts.Count > 0)
            {
                // nmap joins the parts of a list with "or"; brackets keep each rule whole.
                args.Add("--script");
                args.Add(string.Join(" or ", scripts.Select(x => x.Contains(' ') ? $"({x})" : x)));
            }
        }
        return [.. args, "--stats-every", "1s", "-oX", "-", .. range.ToNmapTargets()];
    }
}
