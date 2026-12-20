using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Tip.Core.Identify;

/// <summary>What a device answered to the search question of its maker.</summary>
public sealed record Told(string Brand, string Model, string Name = "");

/// <summary>
/// Search questions of network equipment. The same questions are sent by the tools of the makers, such as
/// WinBox and SADP. They need no password and change nothing. Has no network code.
/// </summary>
public static partial class Discovery
{
    public sealed record Question(string Group, int Port, byte[] Packet, Func<byte[], Told?> Read, int LocalPort = 0);

    public static IReadOnlyList<Question> Questions { get; } =
    [
        new("239.255.255.250", 37020, Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><Probe><Uuid>7E0C1B1E-5C5D-4C0B-9B4E-54495000001A</Uuid><Types>inquiry</Types></Probe>"), Hikvision, 37020),
        new("239.255.255.251", 37810, DahuaQuestion(), Dahua),
        new("255.255.255.255", 10001, [1, 0, 0, 0], Ubiquiti),
        new("255.255.255.255", 5678, [0, 0, 0, 0], MikroTik, 5678),
        new("239.255.255.250", 3702, Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:w=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:n=\"http://www.onvif.org/ver10/network/wsdl\"><e:Header><w:MessageID>uuid:7e0c1b1e-5c5d-4c0b-9b4e-54495000001b</w:MessageID><w:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header><e:Body><d:Probe><d:Types>n:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>"), Onvif),
    ];

    private static XDocument? Xml(byte[] data)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(data), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return XDocument.Load(reader);
        }
        catch (XmlException) { return null; }
    }

    private static string Value(XDocument x, string name) => x.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";

    /// <summary>SADP, the search tool of Hikvision.</summary>
    public static Told? Hikvision(byte[] data) =>
        Xml(data) is { Root.Name.LocalName: "ProbeMatch" } x && Value(x, "DeviceDescription") is { Length: > 0 } model ? new Told("Hikvision", model) : null;

    private static byte[] DahuaQuestion()
    {
        var json = "{\"method\":\"DHDiscover.search\",\"params\":{\"mac\":\"\",\"uni\":1}}"u8.ToArray();
        var packet = new byte[32 + json.Length];
        packet[0] = 0x20;
        "DHIP"u8.CopyTo(packet.AsSpan(4));
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(16), json.Length);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(24), json.Length);
        json.CopyTo(packet, 32);
        return packet;
    }

    public static Told? Dahua(byte[] data)
    {
        var start = Array.IndexOf(data, (byte)'{');
        if (start < 0) return null;
        try
        {
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(data, start, data.Length - start).TrimEnd('\0', '\n', '\r', ' '));
            if (!doc.RootElement.TryGetProperty("params", out var p) || !p.TryGetProperty("deviceInfo", out var i)) return null;
            string Text(string name) => i.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            return Text("DeviceType") is { Length: > 0 } model ? new Told("Dahua", model, Text("MachineName")) : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    public static Told? Ubiquiti(byte[] data)
    {
        if (data.Length < 4 || data[0] is not (1 or 2)) return null;
        string model = "", code = "", name = "";
        for (var i = 4; i + 3 <= data.Length;)
        {
            var (type, length) = (data[i], BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i + 1)));
            if ((i += 3) + length > data.Length) break;
            var text = Encoding.UTF8.GetString(data, i, length).TrimEnd('\0');
            if (type is 0x14 or 0x15 && model.Length == 0) model = text;
            else if (type == 0x0C) code = text;
            else if (type == 0x0B) name = text;
            i += length;
        }
        if (model.Length == 0) model = code;
        return model.Length == 0 && name.Length == 0 ? null : new Told("Ubiquiti", model, name);
    }

    /// <summary>MNDP, the list of neighbours in WinBox.</summary>
    public static Told? MikroTik(byte[] data)
    {
        string board = "", platform = "", name = "";
        for (var i = 4; i + 4 <= data.Length;)
        {
            var (type, length) = (BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i)), BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i + 2)));
            if ((i += 4) + length > data.Length) break;
            var text = Encoding.UTF8.GetString(data, i, length);
            if (type == 5) name = text; else if (type == 8) platform = text; else if (type == 12) board = text;
            i += length;
        }
        return platform.Contains("MikroTik", StringComparison.OrdinalIgnoreCase) ? new Told("MikroTik", board, name) : null;
    }

    /// <summary>Cameras and recorders of most brands. "onvif://www.onvif.org/hardware/IPC-100" holds the model.</summary>
    public static Told? Onvif(byte[] data)
    {
        if (Xml(data) is not { } x) return null;
        var scopes = Value(x, "Scopes").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string Scope(string name) => Uri.UnescapeDataString(scopes.Select(s => ScopeValue().Match(s)).FirstOrDefault(m => m.Success && m.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase))?.Groups[2].Value ?? "");
        var (model, label) = (Scope("hardware"), Scope("name"));
        return model.Length + label.Length == 0 ? null : new Told("", model.Length > 0 ? model : label, label);
    }

    [GeneratedRegex(@"^onvif://www\.onvif\.org/(\w+)/(.+)$", RegexOptions.IgnoreCase)] private static partial Regex ScopeValue();

    // ---- SNMP: only GET with the standard read-only name "public".

    private static readonly byte[] SysDescr = [0x2B, 6, 1, 2, 1, 1, 1, 0], PrinterModel = [0x2B, 6, 1, 2, 1, 25, 3, 2, 1, 3, 1];

    private static byte[] Tlv(byte type, params byte[][] parts)
    {
        var length = parts.Sum(p => p.Length);
        byte[] head = length < 128 ? [type, (byte)length] : [type, 0x81, (byte)length];
        return [.. head, .. parts.SelectMany(p => p)];
    }

    /// <summary>Version 1 fails as a whole when one value is missing, so it asks for the description only.</summary>
    public static byte[] SnmpQuestion(bool version1)
    {
        byte[][] ids = version1 ? [SysDescr] : [SysDescr, PrinterModel];
        byte[] zero = [2, 1, 0];
        var list = Tlv(0x30, [.. ids.Select(id => Tlv(0x30, Tlv(6, id), [5, 0]))]);
        return Tlv(0x30, [2, 1, (byte)(version1 ? 0 : 1)], Tlv(4, "public"u8.ToArray()), Tlv(0xA0, [2, 1, 1], zero, zero, list));
    }

    /// <summary>The description of the system and the printer model of an SNMP answer.</summary>
    public static (string Description, string Printer) SnmpAnswer(byte[] data)
    {
        string description = "", printer = "";
        void Read(ReadOnlySpan<byte> s, int depth)
        {
            byte[]? id = null;
            while (s.Length >= 2 && depth < 8)
            {
                var type = s[0];
                int length = s[1], start = 2;
                if (length >= 0x80)
                {
                    var n = length & 0x7F;
                    if (n is 0 or > 2 || s.Length < 2 + n) return;
                    length = n == 1 ? s[2] : BinaryPrimitives.ReadUInt16BigEndian(s[2..]);
                    start += n;
                }
                if (start + length > s.Length) return;
                var value = s.Slice(start, length);
                if (type is 0x30 or 0xA2) Read(value, depth + 1);
                else if (type == 6) id = value.ToArray();
                else if (type == 4 && id is not null)
                {
                    var text = Encoding.UTF8.GetString(value).TrimEnd('\0');
                    if (id.AsSpan().SequenceEqual(SysDescr)) description = text;
                    else if (id.AsSpan().SequenceEqual(PrinterModel)) printer = text;
                }
                s = s[(start + length)..];
            }
        }
        Read(data, 0);
        return (description, printer);
    }
}
