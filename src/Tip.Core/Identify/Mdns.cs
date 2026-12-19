using System.Buffers.Binary;
using System.Text;

namespace Tip.Core.Identify;

public sealed record MdnsRecord(string Name, string Target, IReadOnlyList<string> Texts);

/// <summary>The part of the DNS format that multicast DNS needs.</summary>
public static class Mdns
{
    private const int Ptr = 12, Txt = 16, HeaderLength = 12, MaxJumps = 16;

    public static byte[] Query(IReadOnlyCollection<string> names)
    {
        using var s = new MemoryStream();
        var header = new byte[HeaderLength];
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4), (ushort)names.Count);
        s.Write(header);
        foreach (var name in names)
        {
            foreach (var label in name.Split('.'))
            {
                s.WriteByte((byte)label.Length);
                s.Write(Encoding.ASCII.GetBytes(label));
            }
            s.Write([0, 0, Ptr, 0x80, 1]); // end of name, type PTR, class IN with the "answer only to me" bit
        }
        return s.ToArray();
    }

    /// <summary>Returns what could be read before the first damaged byte.</summary>
    public static IReadOnlyList<MdnsRecord> Parse(byte[] packet)
    {
        var result = new List<MdnsRecord>();
        if (packet.Length < HeaderLength || (packet[2] & 0x80) == 0) return result; // not an answer
        try
        {
            int questions = U16(packet, 4), records = U16(packet, 6) + U16(packet, 8) + U16(packet, 10);
            var at = HeaderLength;
            for (var i = 0; i < questions; i++) { ReadName(packet, ref at); at += 4; }
            for (var i = 0; i < records && at < packet.Length; i++)
            {
                var name = ReadName(packet, ref at);
                var type = U16(packet, at);
                var length = U16(packet, at + 8);
                at += 10;
                var end = at + length;
                if (end > packet.Length) break;
                var target = "";
                var texts = new List<string>();
                if (type == Ptr) { var p = at; target = ReadName(packet, ref p); }
                for (var p = at; type == Txt && p < end;)
                {
                    int n = packet[p++];
                    if (p + n > end) break;
                    if (n > 0) texts.Add(Encoding.UTF8.GetString(packet, p, n));
                    p += n;
                }
                result.Add(new MdnsRecord(name, target, texts));
                at = end;
            }
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException) { }
        return result;
    }

    private static int U16(byte[] b, int at) => b[at] << 8 | b[at + 1];

    private static string ReadName(byte[] b, ref int at)
    {
        var labels = new List<string>();
        var p = at;
        var jumps = 0;
        while (true)
        {
            int n = b[p];
            if (n >= 0xC0) // the rest of the name is somewhere else in the packet
            {
                if (jumps++ == 0) at = p + 2;
                if (jumps > MaxJumps) throw new ArgumentException("The name is a loop.");
                p = (n & 0x3F) << 8 | b[p + 1];
                continue;
            }
            p++;
            if (n == 0) break;
            labels.Add(Encoding.UTF8.GetString(b, p, n));
            p += n;
        }
        if (jumps == 0) at = p;
        return string.Join('.', labels);
    }
}
