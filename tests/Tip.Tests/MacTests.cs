using Tip.Core.Mac;

namespace Tip.Tests;

public class MacTests
{
    private const string Sample = "# comment\n001122\tSix Co\n0011223\tSeven Co\n001122334\tNine Co\nbad line\n";
    private static VendorDatabase Db => VendorDatabase.Load(new StringReader(Sample));

    [Theory]
    [InlineData("00:11:22:99:00:00", "Six Co")]
    [InlineData("00-11-22-3F-00-00", "Seven Co")]
    [InlineData("0011.2233.4000", "Nine Co")]
    [InlineData("001122334fff", "Nine Co")]
    public void Longest_prefix_wins(string mac, string vendor)
    {
        var v = Db.Lookup(mac);
        Assert.Equal(VendorKind.Known, v.Kind);
        Assert.Equal(vendor, v.Name);
    }

    [Theory]
    [InlineData("02:00:00:00:00:01")]
    [InlineData("A6:00:00:00:00:01")]
    [InlineData("FA:00:00:00:00:01")]
    [InlineData("1E:00:00:00:00:01")]
    public void Random_mac_is_recognised(string mac) => Assert.Equal(VendorKind.Random, Db.Lookup(mac).Kind);

    [Theory]
    [InlineData("F4:00:00:00:00:01")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("00:11:22")]
    [InlineData("zz:11:22:33:44:55")]
    public void Unknown_or_invalid(string? mac) => Assert.Equal(VendorKind.Unknown, Db.Lookup(mac).Kind);

    [Fact]
    public void Formats() => Assert.Equal("00:11:22:AA:BB:CC", MacAddress.Format("0011.22aa.bbcc"));

    [Fact]
    public void Builds_from_ieee_csv()
    {
        const string a = "Registry,Assignment,Organization Name,Organization Address\n" +
                         "MA-L,001122,\"Six, \"\"Best\"\" Co\",\"Street\nCity\"\n" +
                         "MA-L,334455,IEEE Registration Authority,x\nMA-L,667788,Private,\nMA-L,001122,Second,x\n";
        const string b = "Registry,Assignment,Organization Name,Organization Address\nMA-S,334455AAA, Nine  Co ,x\n";
        var sb = new StringWriter();
        var count = VendorFile.Build([new StringReader(a), new StringReader(b)], sb);
        Assert.Equal(3, count);
        var db = VendorDatabase.Load(new StringReader(sb.ToString()));
        Assert.Equal("Six, \"Best\" Co", db.Lookup("001122000000").Name);
        Assert.Equal("Nine Co", db.Lookup("334455AAA000").Name);
        Assert.Equal(VendorKind.Unknown, db.Lookup("334455BBB000").Kind);
    }

    [Fact]
    public void Other_lists_only_fill_gaps()
    {
        const string ieee = "Registry,Assignment,Organization Name,Organization Address\nMA-L,001122,Official,x\n";
        const string wireshark = "# list\n00:11:22\tOther\tOther Ltd\n00:11:23\tShort\tLong Name\n00:11:24:30/28\tSeven\tSeven Ltd\n00:11:25/23\tOdd\tOdd\n";
        const string gist = "001122\tOld\n001126\tOld Co\n001127\tGuess?\nbroken\n";
        var sb = new StringWriter();
        Assert.Equal(4, VendorFile.Build([new StringReader(ieee)], sb, [new StringReader(wireshark), new StringReader(gist)]));
        var db = VendorDatabase.Load(new StringReader(sb.ToString()));
        Assert.Equal("Official", db.Lookup("001122000000").Name);
        Assert.Equal("Long Name", db.Lookup("001123000000").Name);
        Assert.Equal("Seven Ltd", db.Lookup("001124300000").Name);
        Assert.Equal("Old Co", db.Lookup("001126000000").Name);
    }
}
