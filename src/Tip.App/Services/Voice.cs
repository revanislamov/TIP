using Avalonia.Platform;
using Tip.Core.Monitoring;

namespace Tip.App.Services;

/// <summary>The Azerbaijani recordings in Assets/Voice, for example "20.wav" and "offline.wav".</summary>
public static class Voice
{
    private static readonly Lazy<Dictionary<string, byte[]>?> Recordings = new(Load);

    public static bool IsAvailable => Recordings.Value is not null;

    private static Dictionary<string, byte[]>? Load()
    {
        var result = new Dictionary<string, byte[]>();
        foreach (var name in Announcer.Recordings)
        {
            var uri = new Uri($"avares://Tip.App/Assets/Voice/{name}.wav");
            if (!AssetLoader.Exists(uri)) return null;
            using var from = AssetLoader.Open(uri);
            using var to = new MemoryStream();
            from.CopyTo(to);
            result[name] = to.ToArray();
        }
        return result;
    }

    public static byte[]? Sentence(int devices, bool returned) =>
        Recordings.Value is { } all ? Wave.Join(Announcer.Azerbaijani(devices, returned).Select(n => all[n])) : null;
}
