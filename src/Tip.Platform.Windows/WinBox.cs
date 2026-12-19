using System.Diagnostics;
using Microsoft.Win32;
using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

public sealed class WinBox : IWinBox
{
    private static readonly string[] Names = ["winbox64.exe", "winbox.exe"];

    /// <summary>WinBox has no installer, so the folders where people keep it are searched two levels deep.</summary>
    public string? Find()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");
        var downloads = Environment.ExpandEnvironmentVariables(key?.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string ?? Path.Combine(home, "Downloads"));
        string[] folders =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), downloads,
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        ];
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
        foreach (var folder in folders.Where(Directory.Exists))
            foreach (var name in Names)
                if (Directory.EnumerateFiles(folder, name, options).FirstOrDefault() is { } path) return path;
        return null;
    }

    /// <summary>The password is not passed on, because other programs can read a command line.</summary>
    public void Open(string path, string ip, string user)
    {
        if (!Ipv4.TryParse(ip, out _)) return;
        var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
        info.ArgumentList.Add(ip);
        if (user.Length > 0) info.ArgumentList.Add(user);
        Process.Start(info)?.Dispose();
    }
}
