using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Tip.App.Services;
using Tip.App.ViewModels;
using Tip.App.Views;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;
using Tip.Core.Net;
using Tip.Core.Platform;
using Tip.Tests.App;

[assembly: AvaloniaTestApplication(typeof(TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Tip.Tests.App;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Tip.App.App>()
        .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont();
}

internal sealed class FakePlatform : INeighborResolver, IAlertSound, IAutostart, ITerminalLauncher, IRemoteAccess, INmapLocator, IPrivilegeChecker, IMotionPreference, IWinBox
{
    public readonly List<byte[]> Played = [];
    public bool IsSupported => true;
    public bool IsEnabled { get; set; }
    public bool RemoteDesktopSupported => false;
    public bool SharedFoldersSupported => true;
    public bool IsElevated => false;
    public bool CanSendRawPackets => Raw;
    public bool Raw = true;
    public string Opened = "";
    string? IWinBox.Find() => "winbox";
    public void Open(string path, string ip, string user) => Opened = $"{path} {ip} {user}";
    public bool AnimationsEnabled => false;
    public Task<string?> ResolveAsync(string ip, CancellationToken ct) => Task.FromResult<string?>($"00:11:22:00:00:{int.Parse(ip.Split('.')[3]):X2}");
    public void Play(byte[] wave) => Played.Add(wave);
    public void Ping(string ip) { }
    public void TraceRoute(string ip) { }
    public void OpenRemoteDesktop(string ip) { }
    public void OpenSharedFolders(string ip) { }
    public string? NmapPath;
    public string? Find() => NmapPath;
    public PlatformServices Services => new(this, this, this, this, this, this, this, this, this);
}

internal sealed class FakeNetwork : IPinger, ILocalNetwork
{
    public readonly ConcurrentDictionary<string, bool> Down = new();
    public async Task<int?> PingAsync(string ip, TimeSpan timeout, CancellationToken ct)
    {
        await Task.Delay(1, ct);
        return Down.ContainsKey(ip) ? null : int.Parse(ip.Split('.')[3]) % 23;
    }
    public bool IsOnLink(string ip) => true;
    public bool HasGateway => true;
    public string PrimaryAddress => "192.0.2.50";
    public IReadOnlyList<NetworkChoice> Networks => [new("Ethernet", "Example Gigabit", "192.0.2.50", 24, "192.0.2.1"), new("Wi-Fi", "Example Wireless", "198.51.100.7", 24, null)];
}

/// <summary>Knows two devices and sends nothing to the network.</summary>
internal sealed class FakeIdentifier : IDeviceIdentifier, IIdentifySession
{
    public IIdentifySession Start(CancellationToken ct) => this;
    public void Dispose() { }
    public Task<DeviceIdentity> IdentifyAsync(string ip, Vendor vendor, string hostName, CancellationToken ct) => Task.FromResult(ip switch
    {
        "192.0.2.1" => new DeviceIdentity(DeviceKind.Router, "Example GPON"),
        "192.0.2.30" => new DeviceIdentity(DeviceKind.Phone, ""),
        _ => DeviceIdentity.None,
    });
}

internal sealed class FakeUi : IUi
{
    public string Copied = "";
    public readonly MemoryStream Saved = new();
    public Stream? ToOpen;
    private sealed class Keep(MemoryStream inner) : MemoryStream { protected override void Dispose(bool d) { if (d) inner.Write(ToArray()); base.Dispose(d); } }
    public Task<Stream?> SaveFileAsync(string name, string extension) => Task.FromResult<Stream?>(new Keep(Saved));
    public Task<Stream?> OpenFileAsync(string extension) => Task.FromResult(ToOpen);
    public Task CopyAsync(string text) { Copied = text; return Task.CompletedTask; }
    public void OpenUri(string uri) { }
}

/// <summary>A complete app with a fake network and a temporary data folder.</summary>
internal sealed class TestHost : IAsyncDisposable
{
    public readonly string Folder = Directory.CreateTempSubdirectory("tip-app-").FullName;
    public readonly FakePlatform Platform = new();
    public readonly FakeNetwork Network = new();
    public readonly FakeUi Ui = new();
    public readonly TipSession Session;
    public readonly MainViewModel Main;

    public TestHost(params Device[] devices)
    {
        File.WriteAllLines(Path.Combine(Folder, "vendors.txt"), ["001122\tExample Networks"]);
        Session = new TipSession(Folder, Platform.Services, Network, Network, new Core.Monitoring.MonitorOptions { NormalInterval = TimeSpan.FromMilliseconds(300), CableInterval = TimeSpan.FromMilliseconds(200) }, new FakeIdentifier());
        Session.AddMany(devices);
        Main = new MainViewModel(Session, Ui);
    }

    public MainWindow Show(double width = 1180, double height = 720)
    {
        var w = new MainWindow { DataContext = Main, Width = width, Height = height };
        w.Show();
        return w;
    }

    public async Task Until(Func<bool> ok, int seconds = 8)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < end)
        {
            Main.Tick();
            Dispatcher.UIThread.RunJobs();
            if (ok()) return;
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        Assert.Fail("The expected state was not reached.");
    }

    public async ValueTask DisposeAsync()
    {
        await Session.DisposeAsync();
        Directory.Delete(Folder, true);
    }

    public static readonly Device[] Sample =
    [
        new() { Ip = "192.0.2.1", Name = "Router", Group = "Server otağı", Location = "Rack A, port 1" },
        new() { Ip = "192.0.2.2", Name = "Əsas switch", Group = "Server otağı", Location = "Rack A, port 2" },
        new() { Ip = "192.0.2.10", Name = "Printer, 1-ci mərtəbə", Group = "Ofis", Location = "Port 12", Note = "Kartric hər ay dəyişir" },
        new() { Ip = "192.0.2.11", Name = "Kassa", Group = "Ofis", Note = "Reception AP" },
        new() { Ip = "192.0.2.20", Name = "Kamera, giriş", Group = "Kameralar", Location = "PoE switch, port 3" },
        new() { Ip = "192.0.2.21", Name = "Kamera, anbar", Group = "Kameralar" },
        new() { Ip = "192.0.2.30" },
    ];

    /// <summary>The same devices with English names, for the pictures of the English interface.</summary>
    public static readonly Device[] SampleEn =
    [
        new() { Ip = "192.0.2.1", Name = "Router", Group = "Server room", Location = "Rack A, port 1" },
        new() { Ip = "192.0.2.2", Name = "Core switch", Group = "Server room", Location = "Rack A, port 2" },
        new() { Ip = "192.0.2.10", Name = "Printer, 1st floor", Group = "Office", Location = "Port 12", Note = "Toner every month" },
        new() { Ip = "192.0.2.11", Name = "Front desk", Group = "Office", Note = "Reception AP" },
        new() { Ip = "192.0.2.20", Name = "Camera, entrance", Group = "Cameras", Location = "PoE switch, port 3" },
        new() { Ip = "192.0.2.21", Name = "Camera, storage", Group = "Cameras" },
        new() { Ip = "192.0.2.30" },
    ];
}
