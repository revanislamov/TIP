using System.Runtime.InteropServices;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

public sealed partial class AlertSound : IAlertSound
{
    private const uint Async = 0x1, NoDefault = 0x2, Memory = 0x4;

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(nint sound, nint module, uint flags);

    private readonly Lock _lock = new();
    // Windows reads the buffer while playing, so it must stay at one address until the next sound has started.
    private byte[] _playing = [];

    public bool IsSupported => true;

    public void Play(byte[] wave)
    {
        var pinned = GC.AllocateUninitializedArray<byte>(wave.Length, pinned: true);
        wave.CopyTo(pinned, 0);
        lock (_lock)
        {
            PlaySound(Marshal.UnsafeAddrOfPinnedArrayElement(pinned, 0), 0, Async | NoDefault | Memory);
            _playing = pinned;
        }
        GC.KeepAlive(_playing);
    }
}
