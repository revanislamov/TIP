using System.Buffers.Binary;
using Tip.Core.Monitoring;

namespace Tip.Tests;

public class AnnouncerTests
{
    [Theory]
    [InlineData("az", 1, false, "1 offline")]
    [InlineData("az", 2, true, "2 online")]
    [InlineData("az", 12, false, "uplink 10 2 offline")]
    [InlineData("az", 100, false, "uplink 100 offline")]
    [InlineData("tr", 21, false, "uplink 20 1 offline")]
    [InlineData("az", 1245, false, "uplink 1000 2 100 40 5 offline")]
    [InlineData("az", 99999, true, "9 1000 9 100 90 9 online")]
    [InlineData("en", 1, false, "1 offline-one")]
    [InlineData("en", 2, true, "2 online-many")]
    [InlineData("en", 12, false, "uplink 12 offline-many")]
    [InlineData("en", 21, false, "uplink 20 1 offline-many")]
    [InlineData("en", 1100, true, "1 1000 1 100 online-many")]
    [InlineData("ru", 1, false, "1 offline-one")]
    [InlineData("ru", 2, false, "2 offline-few")]
    [InlineData("ru", 5, false, "uplink 5 offline-many")]
    [InlineData("ru", 11, true, "11 online-many")]
    [InlineData("ru", 14, true, "14 online-many")]
    [InlineData("ru", 20, true, "20 online-many")]
    [InlineData("ru", 21, true, "20 1 online-one")]
    [InlineData("ru", 112, true, "100 12 online-many")]
    [InlineData("ru", 2523, false, "uplink 2000 500 20 3 offline-few")]
    public void Sentences(string language, int devices, bool returned, string recordings) => Assert.Equal(recordings, string.Join(' ', Announcer.Sentence(language, devices, returned)));

    [Theory]
    [InlineData("az", 23)]
    [InlineData("tr", 23)]
    [InlineData("en", 34)]
    [InlineData("ru", 52)]
    public void Every_recording_is_known_and_used(string language, int count)
    {
        var used = Enumerable.Range(1, 9999).SelectMany(n => Announcer.Sentence(language, n, false).Concat(Announcer.Sentence(language, n, true))).ToHashSet();
        Assert.Equal(count, Announcer.Recordings(language).Count);
        Assert.Equal(Announcer.Recordings(language).Order(), used.Order());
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
