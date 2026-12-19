using System.Globalization;
using System.Speech.Synthesis;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

/// <summary>The voices of Windows. Nothing is downloaded and no text leaves the computer.</summary>
public sealed class Speech : ISpeech, IDisposable
{
    private readonly Lock _lock = new();
    private readonly SpeechSynthesizer? _synthesizer;
    private readonly Dictionary<string, string> _voices = [];

    public Speech()
    {
        try
        {
            _synthesizer = new SpeechSynthesizer();
            _synthesizer.SetOutputToDefaultAudioDevice();
            foreach (var v in _synthesizer.GetInstalledVoices())
                if (v.Enabled) _voices.TryAdd(v.VoiceInfo.Culture.TwoLetterISOLanguageName, v.VoiceInfo.Name);
        }
        // No audio device, or a Windows edition without speech.
        catch (Exception e) when (e is InvalidOperationException or PlatformNotSupportedException or System.Runtime.InteropServices.COMException or CultureNotFoundException) { _voices.Clear(); }
    }

    public IReadOnlyCollection<string> Languages => _voices.Keys;

    public void Speak(string language, string text)
    {
        if (_synthesizer is null || !_voices.TryGetValue(language, out var voice)) return;
        lock (_lock)
            try
            {
                _synthesizer.SpeakAsyncCancelAll();
                _synthesizer.SelectVoice(voice);
                _synthesizer.SpeakAsync(text);
            }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException) { } // the speakers were unplugged
    }

    public void Dispose() => _synthesizer?.Dispose();
}
