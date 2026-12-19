using System.Diagnostics;
using Tip.Core.Data;
using Tip.Core.Monitoring;
using Tip.Core.Net;
using Tip.Core.Nmap;
using Tip.Platform.Windows;

namespace Tip.Tests.Windows;

/// <summary>Real pings and a real nmap, but only to this computer.</summary>
public class LoopbackTests(ITestOutputHelper output)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Real_ping_answers() =>
        Assert.NotNull(await new SystemPinger().PingAsync("127.0.0.1", TimeSpan.FromSeconds(2), Ct));

    [Fact]
    public async Task Arp_returns_nothing_for_an_address_without_an_owner()
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        Assert.Null(await new NeighborResolver().ResolveAsync("192.0.2.1", limit.Token));
    }

    [Fact]
    public async Task Cable_mode_pings_500_devices_every_second()
    {
        var devices = Enumerable.Range(0, 500).Select(i => new Device { Id = i + 1, Ip = $"127.0.{i / 250 + 1}.{i % 250 + 1}" }).ToList();
        var pinger = new CountingPinger();
        using var network = new LocalNetwork();
        await using var monitor = new MonitorService(pinger, new NeighborResolver(), network, new MonitorOptions());
        monitor.SetDevices(devices);
        monitor.CableMode = true;
        var process = Process.GetCurrentProcess();
        monitor.Start();
        await Task.Delay(2000, Ct);
        var (cpu, count, clock) = (process.TotalProcessorTime, pinger.Count, Stopwatch.StartNew());
        await Task.Delay(10_000, Ct);
        var seconds = clock.Elapsed.TotalSeconds;
        process.Refresh();
        var perDevice = (pinger.Count - count) / seconds / devices.Count;
        output.WriteLine($"{perDevice:F2} pings per device per second, CPU {(process.TotalProcessorTime - cpu).TotalSeconds / seconds:P1} of one core, {process.WorkingSet64 / 1048576} MB");
        Assert.InRange(perDevice, 0.8, 1.2);
        Assert.All(monitor.TakeUpdates(), u => Assert.Equal(DeviceStatus.Online, u.Status));
    }

    [Theory]
    [InlineData("Quick")]
    [InlineData("ProfileWeb")]
    public async Task Installed_nmap_scans_this_computer(string profile)
    {
        var path = new NmapLocator().Find();
        Assert.SkipWhen(path is null, "Nmap is not installed.");
        Assert.True(IpRange.TryParse("127.0.0.1", null, out var range, out _));
        var result = await NmapRunner.RunAsync(path!, NmapCatalog.Profiles.Single(p => p.Id == profile).Settings, range!, null, null, Ct);
        Assert.True(result.Completed, result.Error);
        Assert.Equal("127.0.0.1", Assert.Single(result.Hosts).Ip);
    }

    private sealed class CountingPinger : IPinger
    {
        private readonly SystemPinger _real = new();
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public Task<int?> PingAsync(string ip, TimeSpan timeout, CancellationToken ct)
        {
            Interlocked.Increment(ref _count);
            return _real.PingAsync(ip, timeout, ct);
        }
    }
}
