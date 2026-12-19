using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Tip.Core.Net;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

public sealed class Autostart : IAutostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "TIP";

    public bool IsSupported => Environment.ProcessPath is not null;

    public bool IsEnabled
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(RunKey); return key?.GetValue(ValueName) is string; }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
            else key.DeleteValue(ValueName, false);
        }
    }
}

public sealed class TerminalLauncher : ITerminalLauncher
{
    public bool IsSupported => true;
    public void Ping(string ip) => Run("ping", "-t", ip);
    public void TraceRoute(string ip) => Run("tracert", "-d", ip);

    private static void Run(string command, string option, string ip)
    {
        if (!Ipv4.TryParse(ip, out _)) return;
        var info = new ProcessStartInfo("cmd.exe") { UseShellExecute = true };
        foreach (var a in new[] { "/k", command, option, ip }) info.ArgumentList.Add(a);
        Process.Start(info)?.Dispose();
    }
}

public sealed class RemoteAccess : IRemoteAccess
{
    public bool RemoteDesktopSupported => true;
    public bool SharedFoldersSupported => true;
    public void OpenRemoteDesktop(string ip) { if (Ipv4.TryParse(ip, out _)) Start("mstsc.exe", $"/v:{ip}"); }
    public void OpenSharedFolders(string ip) { if (Ipv4.TryParse(ip, out _)) Start("explorer.exe", $@"\\{ip}"); }

    private static void Start(string program, string argument) =>
        Process.Start(new ProcessStartInfo(program, [argument]) { UseShellExecute = true })?.Dispose();
}

public sealed class NmapLocator : INmapLocator
{
    public string? Find()
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = root.OpenSubKey(@"SOFTWARE\Nmap");
            if (key?.GetValue("") is string folder) folders.Add(folder);
        }
        folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Nmap"));
        folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Nmap"));
        return folders.Where(Path.IsPathFullyQualified).Select(f => Path.Combine(f, "nmap.exe")).FirstOrDefault(File.Exists);
    }
}

public sealed class PrivilegeChecker : IPrivilegeChecker
{
    public bool IsElevated { get; } = Check();

    /// <summary>Npcap lets every user send raw packets unless it was installed with "administrators only".</summary>
    public bool CanSendRawPackets
    {
        get
        {
            if (IsElevated) return true;
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\npcap\Parameters");
            return key?.GetValue("AdminOnly") is 0;
        }
    }

    private static bool Check()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

public sealed partial class MotionPreference : IMotionPreference
{
    private const uint GetClientAreaAnimation = 0x1042;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint param, out int value, uint flags);

    public bool AnimationsEnabled => !SystemParametersInfo(GetClientAreaAnimation, 0, out var on, 0) || on != 0;
}
