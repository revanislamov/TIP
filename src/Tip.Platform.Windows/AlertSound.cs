using System.Runtime.InteropServices;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

/// <summary>Two short tones made in code, so no sound files have to be shipped.</summary>
public sealed partial class AlertSound : IAlertSound
{
    private const int Rate = 22050;
    private const uint Async = 0x1, NoDefault = 0x2, Memory = 0x4;

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(nint sound, nint module, uint flags);

    // Windows reads the buffer while playing, so it must stay at one address.
    private static readonly byte[] Drop = Wave((880, 0.16), (0, 0.05), (587, 0.16), (0, 0.05), (880, 0.16), (0, 0.05), (587, 0.28));
    private static readonly byte[] Return = Wave((587, 0.12), (880, 0.22));

    public bool IsSupported => true;
    public void PlayDrop() => Play(Drop);
    public void PlayReturn() => Play(Return);

    private static void Play(byte[] wave) => PlaySound(Marshal.UnsafeAddrOfPinnedArrayElement(wave, 0), 0, Async | NoDefault | Memory);

    private static byte[] Wave(params (int Hz, double Seconds)[] tones)
    {
        var samples = new List<short>();
        foreach (var (hz, seconds) in tones)
        {
            var n = (int)(Rate * seconds);
            for (var i = 0; i < n; i++)
            {
                var fade = Math.Min(1, Math.Min(i, n - i) / (Rate * 0.008)); // avoids clicks
                samples.Add((short)(Math.Sin(2 * Math.PI * hz * i / Rate) * fade * 11000));
            }
        }
        var bytes = samples.Count * 2;
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        foreach (var v in samples) w.Write(v);
        var pinned = GC.AllocateArray<byte>((int)s.Length, pinned: true);
        s.ToArray().CopyTo(pinned, 0);
        return pinned;
    }
}
