using Tip.Core.Monitoring;

namespace Tip.Tests;

public class TrackerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static DateTimeOffset At(double s) => T0.AddSeconds(s);

    [Fact]
    public void One_miss_is_not_offline_two_are()
    {
        var t = new DeviceTracker();
        Assert.Equal(ChangeKind.None, t.Report(3, At(0)).Kind);
        Assert.Equal(DeviceStatus.Online, t.Status);
        Assert.Equal(ChangeKind.None, t.Report(null, At(5)).Kind);
        Assert.Equal(DeviceStatus.Online, t.Status);
        var c = t.Report(null, At(10));
        Assert.Equal(ChangeKind.Dropped, c.Kind);
        Assert.Equal(At(5), c.DroppedAt);
        Assert.Equal(DeviceStatus.Offline, t.Status);
    }

    [Fact]
    public void Misses_must_be_consecutive()
    {
        var t = new DeviceTracker();
        foreach (var ms in new int?[] { 1, null, 1, null, 1 }) Assert.Equal(ChangeKind.None, t.Report(ms, T0).Kind);
        Assert.Equal(DeviceStatus.Online, t.Status);
    }

    [Fact]
    public void Return_reports_the_whole_outage()
    {
        var t = new DeviceTracker();
        t.Report(1, At(0)); t.Report(null, At(1)); t.Report(null, At(2)); t.Report(null, At(3));
        var c = t.Report(4, At(11));
        Assert.Equal(ChangeKind.Returned, c.Kind);
        Assert.Equal(TimeSpan.FromSeconds(10), At(11) - c.DroppedAt);
    }

    [Fact]
    public void Device_that_never_answered_is_offline_without_a_drop()
    {
        var t = new DeviceTracker();
        Assert.Equal(DeviceStatus.Unknown, t.Status);
        t.Report(null, At(0));
        Assert.Equal(ChangeKind.None, t.Report(null, At(1)).Kind);
        Assert.Equal(DeviceStatus.Offline, t.Status);
        Assert.Equal(ChangeKind.None, t.Report(1, At(2)).Kind);
        Assert.Equal(DeviceStatus.Online, t.Status);
    }

    [Fact]
    public void History_keeps_the_last_30()
    {
        var t = new DeviceTracker();
        for (var i = 0; i < 40; i++) t.Report(i, T0);
        var h = t.History();
        Assert.Equal(30, h.Length);
        Assert.Equal(10, h[0]);
        Assert.Equal(39, h[^1]);
    }

    [Fact]
    public void Reset_after_sleep_forgets_one_miss()
    {
        var t = new DeviceTracker();
        t.Report(1, At(0)); t.Report(null, At(1));
        t.ResetMisses();
        Assert.Equal(ChangeKind.None, t.Report(null, At(9000)).Kind);
        Assert.Equal(DeviceStatus.Online, t.Status);
    }
}
