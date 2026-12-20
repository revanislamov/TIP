using System.Buffers.Binary;
using Tip.Core.Monitoring;

namespace Tip.Tests;

public class AnnouncerTests
{
    [Theory]
    [InlineData(1, false, "1 device went offline.")]
    [InlineData(2, false, "2 devices went offline.")]
    [InlineData(3, false, "Uplink down. 3 devices went offline.")]
    [InlineData(3, true, "3 devices back online.")]
    public void English(int devices, bool returned, string text) => Assert.Equal(text, Announcer.English(devices, returned));

    [Theory]
    [InlineData(1, false, "1 offline")]
    [InlineData(2, true, "2 online")]
    [InlineData(12, false, "uplink 10 2 offline")]
    [InlineData(100, false, "uplink 100 offline")]
    [InlineData(1245, false, "uplink 1000 2 100 40 5 offline")]
    [InlineData(99999, true, "9 1000 9 100 90 9 online")]
    public void Azerbaijani(int devices, bool returned, string recordings) => Assert.Equal(recordings, string.Join(' ', Announcer.Azerbaijani(devices, returned)));

    [Fact]
    public void Every_sentence_uses_only_known_recordings()
    {
        Assert.Equal(23, Announcer.Recordings.Count);
        for (var n = 1; n <= 9999; n++) Assert.Subset(Announcer.Recordings.ToHashSet(), Announcer.Azerbaijani(n, false).ToHashSet());
    }

    [Fact]
    public void Recordings_are_joined_into_one_file()
    {
        var joined = Wave.Join([Wave.Drop, Wave.Return]);
        var pause = Wave.Rate * 60 / 1000 * 2;
        Assert.Equal(44 + (Wave.Drop.Length - 44) + pause + (Wave.Return.Length - 44), joined.Length);
        Assert.Equal(joined.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(joined.AsSpan(4)));
        Assert.Equal(Wave.Return[^100..], joined[^100..]);
        Assert.Equal(joined, Wave.Join([joined])); // the result is a valid recording again
    }

    [Fact]
    public void Another_format_is_refused()
    {
        var stereo = (byte[])Wave.Drop.Clone();
        stereo[22] = 2;
        Assert.Throws<InvalidDataException>(() => Wave.Join([stereo]));
        Assert.Throws<InvalidDataException>(() => Wave.Join(["RIFF"u8.ToArray()]));
        Assert.Throws<InvalidDataException>(() => Wave.Join([Wave.Drop[..60]])); // cut off
    }
}
