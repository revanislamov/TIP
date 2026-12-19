namespace Tip.Core.Platform;

public interface INeighborResolver
{
    /// <summary>MAC address of a device on the local network, or null.</summary>
    Task<string?> ResolveAsync(string ip, CancellationToken ct);
}

public interface IAlertSound
{
    bool IsSupported { get; }
    void PlayDrop();
    void PlayReturn();
}

/// <summary>Voices that are installed in the system.</summary>
public interface ISpeech
{
    /// <summary>Two-letter languages that can be spoken, for example "en".</summary>
    IReadOnlyCollection<string> Languages { get; }
    /// <summary>Speaks in the background. A new text replaces the one that is being spoken.</summary>
    void Speak(string language, string text);
}

/// <summary>The WinBox program of MikroTik, when the user has it.</summary>
public interface IWinBox
{
    string? Find();
    void Open(string path, string ip, string user);
}

public interface IAutostart
{
    bool IsSupported { get; }
    bool IsEnabled { get; set; }
}

public interface ITerminalLauncher
{
    bool IsSupported { get; }
    void Ping(string ip);
    void TraceRoute(string ip);
}

public interface IRemoteAccess
{
    bool RemoteDesktopSupported { get; }
    bool SharedFoldersSupported { get; }
    void OpenRemoteDesktop(string ip);
    void OpenSharedFolders(string ip);
}

public interface INmapLocator
{
    /// <summary>Full path of the installed nmap program, or null.</summary>
    string? Find();
}

public interface IPrivilegeChecker
{
    bool IsElevated { get; }
    /// <summary>Programs can send raw packets, which SYN, UDP and operating system scans need.</summary>
    bool CanSendRawPackets { get; }
}

public interface IMotionPreference
{
    bool AnimationsEnabled { get; }
}
