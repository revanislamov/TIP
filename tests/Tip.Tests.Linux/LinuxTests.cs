using Tip.Platform.Linux;

namespace Tip.Tests.Linux;

public sealed class NeighborTableTests
{
    private const string Table = """
        IP address       HW type     Flags       HW address            Mask     Device
        192.0.2.1        0x1         0x2         aa:bb:cc:00:11:22     *        eth0
        192.0.2.7        0x1         0x0         00:00:00:00:00:00     *        eth0
        192.0.2.8        0x1         0x6         aa:bb:cc:00:11:88     *        eth0
        192.0.2.9        0x1         0x2         00:00:00:00:00:00     *        eth0
        192.0.2.10       0x1         0x2         aa:bb:cc:00:11:aa     *        eth0

        """;

    [Theory]
    [InlineData("192.0.2.1", "AA:BB:CC:00:11:22")]
    [InlineData("192.0.2.8", "AA:BB:CC:00:11:88")] // permanent entry
    [InlineData("192.0.2.7", null)] // incomplete: nobody answered
    [InlineData("192.0.2.9", null)]
    [InlineData("192.0.2.2", null)] // not in the table
    [InlineData("192.0.2.1 ", null)]
    public void Reads_complete_entries_only(string ip, string? mac) => Assert.Equal(mac, NeighborResolver.Find(Table, ip));

    [Fact]
    public void Does_not_match_a_longer_address() =>
        Assert.Null(NeighborResolver.Find("IP address HW type Flags HW address Mask Device\n192.0.2.10 0x1 0x2 aa:bb:cc:00:11:aa * eth0\n", "192.0.2.1"));

    [Fact]
    public void Empty_table() => Assert.Null(NeighborResolver.Find("", "192.0.2.1"));
}

public sealed class DesktopEntryTests
{
    [Theory]
    [InlineData("/opt/TIP/TIP", "\"/opt/TIP/TIP\"")]
    [InlineData("/home/a b/TIP.AppImage", "\"/home/a b/TIP.AppImage\"")]
    [InlineData("/x/$HOME/`a`/\"q\"", "\"/x/\\\\$HOME/\\\\`a\\\\`/\\\\\"q\\\\\"\"")]
    [InlineData("/x/a\\b", "\"/x/a\\\\\\\\b\"")]
    [InlineData("/x/100%", "\"/x/100%%\"")]
    public void Quotes_the_path(string path, string expected) => Assert.Equal(expected, DesktopEntry.Quote(path));

    [Fact]
    public void Autostart_entry_starts_hidden()
    {
        var text = DesktopEntry.Create("/opt/TIP/TIP", "--tray", autostart: true);
        Assert.StartsWith("[Desktop Entry]\n", text);
        Assert.Contains("\nExec=\"/opt/TIP/TIP\" --tray\n", text);
        Assert.Contains("\nX-GNOME-Autostart-enabled=true\n", text);
        Assert.DoesNotContain("\r", text);
    }
}
