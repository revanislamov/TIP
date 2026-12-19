using Tip.Core.Net;

namespace Tip.Tests;

public class IpRangeTests
{
    private static IpRange Ok(string text, string? local = null)
    {
        Assert.True(IpRange.TryParse(text, local, out var range, out var error), error.ToString());
        return range!;
    }

    [Theory]
    [InlineData("192.0.2.7", 1, "192.0.2.7", "192.0.2.7")]
    [InlineData("192.0.2.1-254", 254, "192.0.2.1", "192.0.2.254")]
    [InlineData("192.0.2.10-192.0.2.12", 3, "192.0.2.10", "192.0.2.12")]
    [InlineData("192.0.2.0/24", 254, "192.0.2.1", "192.0.2.254")]
    [InlineData("192.0.2.77/24", 254, "192.0.2.1", "192.0.2.254")]
    [InlineData("192.0.2.4/31", 2, "192.0.2.4", "192.0.2.5")]
    [InlineData("192.0.2.4/32", 1, "192.0.2.4", "192.0.2.4")]
    [InlineData("198.18.0.0/16", 65534, "198.18.0.1", "198.18.255.254")]
    [InlineData(" 192.0.2.1 - 3 ", 3, "192.0.2.1", "192.0.2.3")]
    public void Parses(string text, int count, string first, string last)
    {
        var r = Ok(text);
        Assert.Equal(count, r.Addresses.Count);
        Assert.Equal(first, Ipv4.Format(r.Addresses[0]));
        Assert.Equal(last, Ipv4.Format(r.Addresses[^1]));
    }

    [Fact]
    public void Several_ranges_are_merged_without_duplicates()
    {
        var r = Ok("192.0.2.5-9, 192.0.2.8-12; 198.51.100.1\n192.0.2.1");
        Assert.Equal(10, r.Addresses.Count);
        Assert.Equal("192.0.2.1", Ipv4.Format(r.Addresses[0]));
    }

    [Fact]
    public void Short_range_uses_the_local_network() =>
        Assert.Equal("192.0.2.1", Ipv4.Format(Ok("1-254", "192.0.2.40").Addresses[0]));

    [Theory]
    [InlineData("", RangeError.Empty)]
    [InlineData("1-254", RangeError.Invalid)]
    [InlineData("192.0.2.300", RangeError.Invalid)]
    [InlineData("192.0.2", RangeError.Invalid)]
    [InlineData("192.0.2.01", RangeError.Invalid)]
    [InlineData("192.0.2.9-3", RangeError.Reversed)]
    [InlineData("192.0.2.0/33", RangeError.Invalid)]
    [InlineData("10.0.0.0/8", RangeError.TooLarge)]
    [InlineData("0.0.0.0-255.255.255.255", RangeError.TooLarge)]
    [InlineData("192.0.2.1 --script=x", RangeError.Invalid)]
    [InlineData("-iL file", RangeError.Invalid)]
    [InlineData("example.com", RangeError.Invalid)]
    public void Rejects(string text, RangeError expected)
    {
        Assert.False(IpRange.TryParse(text, null, out _, out var error));
        Assert.Equal(expected, error);
    }

    [Fact]
    public void Nmap_targets_are_compact()
    {
        Assert.Equal(["192.0.2.1-254"], Ok("192.0.2.0/24").ToNmapTargets());
        Assert.Equal(["192.0.2.3", "192.0.2.7-8"], Ok("192.0.2.3,192.0.2.7-8").ToNmapTargets());
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("0.0.0.0-0.0.0.5")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    public void Rejects_addresses_that_no_device_has(string text)
    {
        Assert.False(IpRange.TryParse(text, null, out _, out var error));
        Assert.Equal(RangeError.Invalid, error);
    }
}
