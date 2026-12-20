using System.Collections.Concurrent;
using Avalonia.Platform;
using Tip.Core.Monitoring;

namespace Tip.App.Services;

/// <summary>The recordings in Assets/Voice, for example "az/20.wav" and "en/uplink.wav". A language is loaded when it is first used.</summary>
public static class Voice
{
    public static readonly string[] Languages = ["az", "en", "tr", "ru"];
    private static readonly ConcurrentDictionary<string, Dictionary<string, byte[]>?> Loaded = new();

    public static bool IsAvailable(string language) => Recordings(language) is not null;

    private static Dictionary<string, byte[]>? Recordings(string language) => Loaded.GetOrAdd(language, Load);

    private static Dictionary<string, byte[]>? Load(string language)
    {
        var result = new Dictionary<string, byte[]>();
        foreach (var name in Announcer.Recordings(language))
        {
            var uri = new Uri($"avares://Tip.App/Assets/Voice/{language}/{name}.wav");
            if (!AssetLoader.Exists(uri)) return null;
            using var from = AssetLoader.Open(uri);
            using var to = new MemoryStream();
            from.CopyTo(to);
            result[name] = to.ToArray();
        }
        return result;
    }

    /// <summary>One alert as a WAV file, or null when a recording is missing.</summary>
    public static byte[]? Sentence(string language, int devices, bool returned) =>
        Recordings(language) is { } all ? Wave.Join(Announcer.Sentence(language, devices, returned).Select(n => all[n])) : null;
}
