using System.Diagnostics;
using Tip.Core.Platform;

namespace Tip.Platform.Linux;

/// <summary>Plays the WAV with the player of the sound system: PipeWire, PulseAudio or ALSA.</summary>
public sealed class AlertSound : IAlertSound
{
    private static readonly (string Name, string[] Options)[] Players = [("pw-play", []), ("paplay", []), ("aplay", ["-q"])];

    private readonly Lock _lock = new();
    private readonly (string Path, string[] Options)? _player;
    private Process? _playing;

    public AlertSound()
    {
        foreach (var (name, options) in Players)
            if (Programs.Find(name) is { } path) { _player = (path, options); break; }
    }

    public bool IsSupported => _player is not null;

    public void Play(byte[] wave)
    {
        if (_player is not { } player) return;
        try
        {
            var file = Path.Combine(Folder(), $"tip-sound-{Environment.ProcessId}-{Guid.NewGuid():N}.wav");
            File.WriteAllBytes(file, wave);
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            var info = new ProcessStartInfo(player.Path) { UseShellExecute = false, RedirectStandardError = true };
            foreach (var o in player.Options) info.ArgumentList.Add(o);
            info.ArgumentList.Add(file);
            info.Environment.Remove("LD_LIBRARY_PATH");
            lock (_lock)
            {
                // A new sound replaces the one that is playing.
                try { if (_playing is { HasExited: false }) _playing.Kill(); } catch (InvalidOperationException) { }
                _playing?.Dispose();
                var process = new Process { StartInfo = info, EnableRaisingEvents = true };
                process.Exited += (_, _) => Delete(file);
                if (!process.Start()) { Delete(file); return; }
                process.StandardError.ReadToEndAsync(); // keeps the pipe from filling
                _playing = process;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
    }

    private static string Folder() =>
        Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } run && Directory.Exists(run) ? run : Path.GetTempPath();

    private static void Delete(string file) { try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}
