using System.Text.RegularExpressions;
using Tip.App.Services;

namespace Tip.Tests.App;

public partial class TextTests
{
    [GeneratedRegex(@"\{\d\}")] private static partial Regex Placeholder();

    [Theory]
    [InlineData("az")]
    [InlineData("tr")]
    [InlineData("ru")]
    public void Every_language_has_the_same_texts_and_placeholders(string language)
    {
        Assert.Contains(language, L.Languages);
        var (az, en) = (L.Read(language), L.Read("en"));
        Assert.Equal(az.Keys.Order(), en.Keys.Order());
        foreach (var key in az.Keys)
        {
            Assert.NotEmpty(az[key]);
            Assert.NotEmpty(en[key]);
            Assert.Equal((key, Parts(az[key])), (key, Parts(en[key])));
        }
        static string Parts(string text) => string.Join(" ", Placeholder().Matches(text).Select(m => m.Value).Order());
    }
}
