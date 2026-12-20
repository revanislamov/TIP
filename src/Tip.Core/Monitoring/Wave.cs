using System.Buffers.Binary;

namespace Tip.Core.Monitoring;

/// <summary>WAV sounds with one channel and 16 bits. Made here, so that a platform only has to play them.</summary>
public static class Wave
{
    public const int Rate = 24000;
    private const int HeaderLength = 44;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(60);

    public static byte[] Drop { get; } = Tones((880, 0.16), (0, 0.05), (587, 0.16), (0, 0.05), (880, 0.16), (0, 0.05), (587, 0.28));
    public static byte[] Return { get; } = Tones((587, 0.12), (880, 0.22));

    private static byte[] Tones(params (int Hz, double Seconds)[] tones)
    {
        var samples = new List<byte>();
        foreach (var (hz, seconds) in tones)
        {
            var n = (int)(Rate * seconds);
            for (var i = 0; i < n; i++)
            {
                var fade = Math.Min(1, Math.Min(i, n - i) / (Rate * 0.008)); // avoids clicks
                samples.AddRange(BitConverter.GetBytes((short)(Math.Sin(2 * Math.PI * hz * i / Rate) * fade * 11000)));
            }
        }
        return File([.. samples]);
    }

    private static byte[] File(byte[] samples)
    {
        var file = new byte[HeaderLength + samples.Length];
        void Number(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(at), value);
        "RIFF"u8.CopyTo(file); Number(4, file.Length - 8); "WAVEfmt "u8.CopyTo(file.AsSpan(8)); Number(16, 16);
        Number(20, 1 | 1 << 16); Number(24, Rate); Number(28, Rate * 2); Number(32, 2 | 16 << 16); // PCM, one channel; 2 bytes, 16 bits
        "data"u8.CopyTo(file.AsSpan(36)); Number(40, samples.Length);
        samples.CopyTo(file, HeaderLength);
        return file;
    }

    /// <summary>Puts recordings together into one sound.</summary>
    /// <exception cref="InvalidDataException">A recording has another format.</exception>
    public static byte[] Join(IEnumerable<byte[]> recordings)
    {
        var pause = new byte[(int)(Rate * Pause.TotalSeconds) * 2];
        var all = new List<byte>();
        foreach (var r in recordings)
        {
            if (all.Count > 0) all.AddRange(pause);
            all.AddRange(Samples(r));
        }
        return File([.. all]);
    }

    private static ReadOnlySpan<byte> Samples(byte[] file)
    {
        ReadOnlySpan<byte> s = file;
        if (s.Length < 12 || !s[..4].SequenceEqual("RIFF"u8) || !s[8..12].SequenceEqual("WAVE"u8)) throw new InvalidDataException("Not a WAV file.");
        var known = false;
        for (var i = 12; i + 8 <= s.Length;)
        {
            var name = s.Slice(i, 4);
            var length = BinaryPrimitives.ReadInt32LittleEndian(s[(i + 4)..]);
            i += 8;
            if (length < 0 || length > s.Length - i) break;
            var part = s.Slice(i, length);
            if (name.SequenceEqual("fmt "u8) && length >= 16)
                known = BinaryPrimitives.ReadInt32LittleEndian(part) == (1 | 1 << 16) && BinaryPrimitives.ReadInt32LittleEndian(part[4..]) == Rate && BinaryPrimitives.ReadInt16LittleEndian(part[14..]) == 16;
            else if (name.SequenceEqual("data"u8) && known) return part;
            i += length + (length & 1);
        }
        throw new InvalidDataException($"Recordings must be WAV, PCM 16 bit, one channel, {Rate} Hz.");
    }
}
