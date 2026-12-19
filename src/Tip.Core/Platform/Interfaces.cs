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
}

public interface IMotionPreference
{
    bool AnimationsEnabled { get; }
}
