using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;

namespace Tip.App.Services;

/// <summary>Texts of the current language. Views use them as {DynamicResource Key}, so a change applies at once.</summary>
public static class L
{
    public static readonly string[] Languages = ["az", "en", "tr", "ru"];
    private static Dictionary<string, string> _texts = Read("az");

    public static string Current { get; private set; } = "az";
    public static event Action? Changed;

    public static Dictionary<string, string> Read(string language)
    {
        using var s = typeof(L).Assembly.GetManifestResourceStream($"{language}.json")!;
        return JsonSerializer.Deserialize(s, TextJson.Default.DictionaryStringString)!;
    }

    public static void Use(string? language)
    {
        Current = Languages.Contains(language) ? language! : "az";
        _texts = Read(Current);
        if (Application.Current is { } app)
            foreach (var (key, text) in _texts) app.Resources[key] = text;
        Changed?.Invoke();
    }

    public static string T(string key) => _texts.GetValueOrDefault(key, key);
    public static string F(string key, params object[] args) => string.Format(T(key), args);

    public static string Duration(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        if (t.TotalMinutes < 1) return F("Time.S", (int)t.TotalSeconds);
        if (t.TotalHours < 1) return F("Time.M", t.Minutes, t.Seconds);
        return t.TotalDays < 1 ? F("Time.H", t.Hours, t.Minutes) : F("Time.D", (int)t.TotalDays, t.Hours);
    }

    public static string Time(DateTimeOffset t) => t.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
}

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class TextJson : JsonSerializerContext;
