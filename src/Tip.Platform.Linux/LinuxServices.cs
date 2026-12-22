using System.Text;
using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Platform.Linux;

/// <summary>The path to start this program with. Inside an AppImage the program runs from a new folder each time, so its file is used.</summary>
public static class Launcher
{
    public static string? Path =>
        Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } image && File.Exists(image) ? image : Environment.ProcessPath;
}

/// <summary>The autostart folder of the XDG specification, which GNOME, KDE, Xfce, Cinnamon and MATE read.</summary>
public sealed class Autostart : IAutostart
{
    private static string File => System.IO.Path.Combine(ConfigHome(), "autostart", "tip.desktop");

    public bool IsSupported => Launcher.Path is not null;

    public bool IsEnabled
    {
        get => System.IO.File.Exists(File);
        set
        {
            try
            {
                if (!value) { System.IO.File.Delete(File); return; }
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(File)!);
                System.IO.File.WriteAllText(File, DesktopEntry.Create(Launcher.Path!, "--tray", autostart: true), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static string ConfigHome() =>
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } c && System.IO.Path.IsPathFullyQualified(c)
            ? c : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
}

public static class DesktopEntry
{
    /// <summary>A desktop entry that starts the program. The path is quoted as the specification asks.</summary>
    public static string Create(string program, string? argument, bool autostart)
    {
        List<string> lines =
        [
            "[Desktop Entry]", "Type=Application", "Name=TIP", "Comment=Ping monitor, cable finder and network scanner",
            $"Exec={Quote(program)}{(argument is null ? "" : " " + argument)}",
            "Icon=tip", "Terminal=false", "Categories=Network;Monitor;", "StartupWMClass=TIP",
        ];
        if (autostart) lines.Add("X-GNOME-Autostart-enabled=true");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    /// Quotes a path for Exec. The quoting rule escapes " ` $ \ with a backslash, and the string rule, which is applied first,
    /// needs that backslash written twice. A % would be read as a field code.
    /// </summary>
    internal static string Quote(string path)
    {
        var b = new StringBuilder("\"");
        foreach (var c in path)
        {
            if (c == '\\') b.Append(@"\\\\");
            else if (c is '"' or '`' or '$') b.Append(@"\\").Append(c);
            else if (c == '%') b.Append("%%");
            else b.Append(c);
        }
        return b.Append('"').ToString();
    }
}

/// <summary>Opens a terminal of the desktop. Every terminal takes the command in its own way.</summary>
public sealed class TerminalLauncher : ITerminalLauncher
{
    // The trap keeps the window open after Ctrl+C has stopped ping; the command gets the address as an argument, never as text.
    private const string PingScript = "trap : INT; ping \"$1\"; echo; exec \"${SHELL:-sh}\"";
    private const string TraceScript = "trap : INT; if command -v traceroute >/dev/null; then traceroute -n \"$1\"; else tracepath -n \"$1\"; fi; echo; exec \"${SHELL:-sh}\"";

    private static readonly (string Name, string[] Before)[] Terminals =
    [
        ("xdg-terminal-exec", []),
        ("x-terminal-emulator", ["-e"]),
        ("ptyxis", ["--"]),
        ("kgx", ["--"]),
        ("gnome-terminal", ["--"]),
        ("konsole", ["-e"]),
        ("xfce4-terminal", ["-x"]),
        ("mate-terminal", ["-x"]),
        ("lxterminal", ["-e"]),
        ("tilix", ["-e"]),
        ("terminator", ["-x"]),
        ("kitty", []),
        ("alacritty", ["-e"]),
        ("foot", []),
        ("wezterm", ["start", "--"]),
        ("xterm", ["-e"]),
    ];

    private readonly (string Path, string[] Before)? _terminal;

    public TerminalLauncher()
    {
        foreach (var (name, before) in Terminals)
            if (Programs.Find(name) is { } path) { _terminal = (path, before); break; }
    }

    public bool IsSupported => _terminal is not null && Programs.Find("sh") is not null;
    public void Ping(string ip) => Run(PingScript, ip);
    public void TraceRoute(string ip) => Run(TraceScript, ip);

    private void Run(string script, string ip)
    {
        if (_terminal is not { } t || !Ipv4.TryParse(ip, out _)) return;
        Programs.Start(t.Path, [.. t.Before, "sh", "-c", script, "sh", ip]);
    }
}

public sealed class RemoteAccess : IRemoteAccess
{
    private readonly string? _freeRdp = Programs.FindFirst("xfreerdp3", "xfreerdp", "sdl-freerdp3", "sdl-freerdp", "wlfreerdp");
    private readonly string? _remmina = Programs.Find("remmina");
    private readonly string? _open = Programs.Find("xdg-open");

    public bool RemoteDesktopSupported => _freeRdp is not null || _remmina is not null;
    public bool SharedFoldersSupported => _open is not null;

    public void OpenRemoteDesktop(string ip)
    {
        if (!Ipv4.TryParse(ip, out _)) return;
        if (_remmina is not null) Programs.Start(_remmina, ["-c", $"rdp://{ip}"]);
        else if (_freeRdp is not null) Programs.Start(_freeRdp, [$"/v:{ip}", "/dynamic-resolution"]);
    }

    public void OpenSharedFolders(string ip)
    {
        if (_open is not null && Ipv4.TryParse(ip, out _)) Programs.Start(_open, [$"smb://{ip}/"]);
    }
}

public sealed class NmapLocator : INmapLocator
{
    public string? Find() => Programs.Find("nmap");
}

public sealed class PrivilegeChecker : IPrivilegeChecker
{
    public bool IsElevated { get; } = Environment.IsPrivilegedProcess;

    /// <summary>Nmap sends raw packets only as root; TIP does not run nmap with other rights.</summary>
    public bool CanSendRawPackets => IsElevated;
}

/// <summary>GNOME and the desktops built on it keep the choice in gsettings, KDE in kdeglobals. Unknown means animations are on.</summary>
public sealed class MotionPreference : IMotionPreference
{
    public bool AnimationsEnabled { get; } = Read();

    private static bool Read()
    {
        var desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        if (desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase)) return Kde();
        var gnome = Programs.Output("gsettings", TimeSpan.FromSeconds(2), "get", "org.gnome.desktop.interface", "enable-animations");
        return gnome?.Trim() != "false";
    }

    private static bool Kde()
    {
        try
        {
            var file = Path.Combine(Autostart.ConfigHome(), "kdeglobals");
            if (!File.Exists(file)) return true;
            var line = File.ReadLines(file).FirstOrDefault(l => l.StartsWith("AnimationDurationFactor=", StringComparison.Ordinal));
            return line is null || !double.TryParse(line.AsSpan(24), System.Globalization.CultureInfo.InvariantCulture, out var f) || f > 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }
}
