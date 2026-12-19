using Tip.Core.Monitoring;

namespace Tip.Tests;

public class CableTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static DateTimeOffset At(double s) => T0.AddSeconds(s);

    [Fact]
    public void Single_cable_opens_one_card_after_the_window()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1.8));
        Assert.Empty(w.Tick(At(2)));
        var a = Assert.Single(w.Tick(At(3.9)));
        Assert.False(a.IsSwitch);
        Assert.False(a.IsResolved);
        Assert.Empty(w.Tick(At(5)));
    }

    [Fact]
    public void Devices_that_drop_together_are_one_switch_alert()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1.8)); w.Dropped(2, At(0.9), At(2.7)); w.Dropped(3, At(1.5), At(3.3));
        var a = Assert.Single(w.Tick(At(4)));
        Assert.True(a.IsSwitch);
        Assert.Equal(3, a.Members.Count);
    }

    [Fact]
    public void Late_member_joins_the_open_card()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1.8));
        var first = Assert.Single(w.Tick(At(4)));
        w.Dropped(2, At(1.9), At(4.2));
        var again = Assert.Single(w.Tick(At(4.3)));
        Assert.Equal(first.Id, again.Id);
        Assert.True(again.IsSwitch);
    }

    [Fact]
    public void Drops_far_apart_are_separate()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1)); w.Dropped(2, At(2.5), At(3.5));
        Assert.Equal(2, w.Tick(At(10)).Count);
    }

    [Fact]
    public void Card_resolves_when_all_return()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1)); w.Dropped(2, At(0), At(1)); w.Tick(At(4));
        w.Returned(1, At(8));
        Assert.False(Assert.Single(w.Tick(At(8))).IsResolved);
        w.Returned(2, At(9));
        var a = Assert.Single(w.Tick(At(9)));
        Assert.True(a.IsResolved);
        Assert.Equal(TimeSpan.FromSeconds(9), a.Duration(At(100)));
    }

    [Fact]
    public void Flapping_device_reuses_its_card()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1));
        var id = Assert.Single(w.Tick(At(4))).Id;
        for (var i = 1; i <= 5; i++)
        {
            w.Returned(1, At(i * 6)); w.Dropped(1, At(i * 6 + 2), At(i * 6 + 3));
            var a = Assert.Single(w.Tick(At(i * 6 + 4)));
            Assert.Equal(id, a.Id);
            Assert.False(a.IsResolved);
        }
    }

    [Fact]
    public void Deleted_device_leaves_its_card()
    {
        var w = new CableWatcher();
        w.Dropped(1, At(0), At(1)); w.Tick(At(4));
        w.Forget(1);
        Assert.True(Assert.Single(w.Tick(At(5))).IsResolved);
    }
}
