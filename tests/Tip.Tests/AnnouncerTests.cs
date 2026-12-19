using Tip.Core.Monitoring;

namespace Tip.Tests;

public class AnnouncerTests
{
    [Theory]
    [InlineData(1, false, "1 device went offline.")]
    [InlineData(2, false, "2 devices went offline.")]
    [InlineData(3, false, "Uplink down. 3 devices went offline.")]
    [InlineData(3, true, "3 devices back online.")]
    public void English(int devices, bool returned, string text) => Assert.Equal(("en", text), Announcer.Say("en", ["ru", "en"], devices, returned));

    [Theory]
    [InlineData(1, "bir cihaz oflayn oldu.")]
    [InlineData(12, "Aplink çıxdı. on iki cihaz oflayn oldu.")]
    [InlineData(100, "Aplink çıxdı. yüz cihaz oflayn oldu.")]
    [InlineData(1245, "Aplink çıxdı. min iki yüz qırx beş cihaz oflayn oldu.")]
    public void Azerbaijani(int devices, string text) => Assert.Equal(("az", text), Announcer.Say("az", ["az", "tr", "ru"], devices, false));

    [Fact]
    public void Another_voice_reads_azerbaijani_when_there_is_no_own_voice()
    {
        Assert.Equal("tr", Announcer.Say("az", ["ru", "tr", "en"], 1, false)!.Value.Voice);
        Assert.Equal(("ru", "Аплинк чихды. беш джихаз оффлайн олду."), Announcer.Say("az", ["ru", "en"], 5, false));
        Assert.Equal(("ru", "Аплинк чихды. ики юзз етьмиш доккуз джихаз оффлайн олду."), Announcer.Say("az", ["ru"], 279, false));
        Assert.Null(Announcer.Say("az", ["en"], 5, false));
        Assert.Null(Announcer.Say("en", ["ru"], 5, false));
        Assert.Null(Announcer.Say("en", ["en"], 0, false));
    }
}
