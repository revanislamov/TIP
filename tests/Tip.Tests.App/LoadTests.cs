using System.Diagnostics;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Tip.Core.Data;

namespace Tip.Tests.App;

public class LoadTests(ITestOutputHelper output)
{
    /// <summary>500 devices in cable mode while some of them drop and return. Measures the time the UI thread is blocked.</summary>
    [AvaloniaFact]
    public async Task The_window_stays_responsive_with_500_devices()
    {
        var devices = Enumerable.Range(0, 500).Select(i => new Device { Ip = $"198.18.{i / 250}.{i % 250 + 1}", Name = $"Device {i + 1}", Group = $"Group {i % 10}" }).ToArray();
        await using var h = new TestHost(devices);
        var w = h.Show();
        h.Session.Monitor.Start();
        h.Main.Cable.ToggleCommand.Execute(null);
        await h.Until(() => h.Main.Devices.OnlineCount == 500, 20);

        var blocked = new List<double>();
        for (var i = 0; i < 40; i++)
        {
            if (i % 10 == 5) h.Network.Down[devices[i].Ip] = true;
            if (i % 10 == 9) h.Network.Down.Clear();
            await Task.Delay(100, TestContext.Current.CancellationToken);
            var clock = Stopwatch.StartNew();
            h.Main.Tick();
            Dispatcher.UIThread.RunJobs();
            w.CaptureRenderedFrame();
            blocked.Add(clock.Elapsed.TotalMilliseconds);
        }
        w.Close();
        blocked.Sort();
        output.WriteLine($"UI thread per update with drawing: median {blocked[20]:F0} ms, longest {blocked[^1]:F0} ms");
        Assert.True(blocked[20] < 100, $"The median was {blocked[20]:F0} ms.");
    }
}
