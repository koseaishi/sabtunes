using Sabtunes.Plugins;

namespace Sabtunes.Tests.Core;

public sealed class PluralFormTests
{
    [Theory]
    [InlineData("ru", 0, 2)]
    [InlineData("ru", 1, 0)]
    [InlineData("ru", 3, 1)]
    [InlineData("ru", 5, 2)]
    [InlineData("ru", 11, 2)]
    [InlineData("ru", 13, 2)]
    [InlineData("ru", 21, 0)]
    [InlineData("ru", 104, 1)]
    [InlineData("ru", 112, 2)]
    [InlineData("ja", 1, 0)]
    [InlineData("ja", 7, 0)]
    [InlineData("en", 1, 0)]
    [InlineData("en", 0, 1)]
    public void Form_FitsTheNumber(string language, int count, int expected) =>
        Assert.Equal(expected, PluralForms.Find(language, count));
}
