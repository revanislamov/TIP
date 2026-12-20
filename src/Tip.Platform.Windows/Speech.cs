using System.Globalization;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

/// <summary>The English voice of Windows. Nothing is downloaded and no text leaves the computer.</summary>
public sealed class Speech : ISpeech, IDisposable
{
    private readonly Lock _lock = new();
    private readonly SpeechSynthesizer? _synthesizer;

    public Speech()
    {
        try
        {
            var s = new SpeechSynthesizer();
            s.SetOutputToDefaultAudioDevice();
            var voice = s.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "en");
            if (voice is null) { s.Dispose(); return; }
            s.SelectVoice(voice.VoiceInfo.Name);
            _synthesizer = s;
        }
        // No audio device, or a Windows edition without speech.
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or PlatformNotSupportedException or COMException or CultureNotFoundException) { }
    }

    public bool IsSupported => _synthesizer is not null;

    public void Speak(string text)
    {
        lock (_lock)
            try
            {
                _synthesizer?.SpeakAsyncCancelAll();
                _synthesizer?.SpeakAsync(text);
            }
            catch (Exception e) when (e is InvalidOperationException or COMException) { } // the speakers were unplugged
    }

    public void Dispose() => _synthesizer?.Dispose();
}
