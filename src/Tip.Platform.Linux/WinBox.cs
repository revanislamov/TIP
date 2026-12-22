using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Platform.Linux;

/// <summary>WinBox 4 has a Linux version. It has no installer, so PATH and the folders where people keep it are searched.</summary>
public sealed class WinBox : IWinBox
{
    private static readonly string[] Names = ["WinBox", "winbox", "winbox4"];

    public string? Find()
    {
        foreach (var name in Names)
            if (Programs.Find(name) is { } path) return path;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
        foreach (var folder in new[] { "Downloads", "Desktop", "Applications", ".local/bin", "bin" }.Select(f => Path.Combine(home, f)).Where(Directory.Exists))
            foreach (var name in Names)
                if (Directory.EnumerateFiles(folder, name, options).FirstOrDefault(Programs.IsExecutable) is { } path) return path;
        return null;
    }

    /// <summary>The password is not passed on, because other programs can read a command line.</summary>
    public void Open(string path, string ip, string user)
    {
        if (!Ipv4.TryParse(ip, out _)) return;
        Programs.Start(path, user.Length > 0 ? [ip, user] : [ip]);
    }
}
