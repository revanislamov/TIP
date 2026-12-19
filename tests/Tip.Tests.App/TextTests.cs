using System.Text.RegularExpressions;
using Tip.App.Services;

namespace Tip.Tests.App;

public partial class TextTests
{
    [GeneratedRegex(@"\{\d\}")] private static partial Regex Placeholder();

    [Fact]
    public void Both_languages_have_the_same_texts_and_placeholders()
    {
        var (az, en) = (L.Read("az"), L.Read("en"));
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
