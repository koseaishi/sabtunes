using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.Core.Appearance;

public sealed class ThemeCatalogTests
{
    public static TheoryData<string> Keys()
    {
        var data = new TheoryData<string>();
        foreach (var parameter in ThemeCatalog.Parameters)
        {
            data.Add(parameter.Key);
        }

        return data;
    }

    [Fact]
    public void Keys_AreUnique() =>
        Assert.Equal(ThemeCatalog.Parameters.Count, ThemeCatalog.Parameters.Select(parameter => parameter.Key).Distinct().Count());

    [Theory]
    [MemberData(nameof(Keys))]
    public void Default_IsAlreadyCanonical(string key)
    {
        var parameter = ThemeCatalog.Get(key);

        Assert.Equal(parameter.DefaultValue, ThemeCatalog.Normalize(parameter, parameter.DefaultValue));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void Number_DefaultLiesWithinItsRange(string key)
    {
        var parameter = ThemeCatalog.Get(key);
        if (parameter.Kind != ThemeParameterKind.Number)
        {
            return;
        }

        var value = double.Parse(parameter.DefaultValue, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(value, parameter.Minimum, parameter.Maximum);
    }

    [Theory]
    [InlineData("10000", "400")]
    [InlineData("-5", "80")]
    [InlineData("168.4", "168")]
    public void Normalize_Number_ClampsAndSnaps(string value, string expected) =>
        Assert.Equal(expected, ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.GridArtSize), value));

    [Fact]
    public void Normalize_Number_NotANumber_FallsBackToDefault()
    {
        var parameter = ThemeCatalog.Get(ThemeKeys.GridArtSize);

        Assert.Equal(parameter.DefaultValue, ThemeCatalog.Normalize(parameter, "not a number"));
    }

    [Fact]
    public void Normalize_Number_SnapsToHalfSteps() =>
        Assert.Equal("13.5", ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.BaseFontSize), "13.4"));

    [Fact]
    public void Normalize_Number_WithAPrecision_KeepsValuesFinerThanTheStep() =>
        Assert.Equal("38.47", ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.PlaylistAlbumShare), "38.468"));

    [Fact]
    public void Normalize_Choice_MatchesIgnoringCase() =>
        Assert.Equal("BetweenItemsOnly", ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.GridSpacing), "betweenitemsonly"));

    [Fact]
    public void Normalize_Choice_UnknownFallsBackToDefault() =>
        Assert.Equal("Uniform", ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.GridSpacing), "Sideways"));

    [Fact]
    public void Normalize_Colour_BecomesHex() =>
        Assert.Equal("#E07B3C", ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.AccentColor), "rgb(224, 123, 60)"));

    [Fact]
    public void Normalize_Toggle_AcceptsAnyCase() =>
        Assert.Equal("false", ThemeCatalog.Normalize(ThemeCatalog.Get(ThemeKeys.ShowDetails), "False"));

    [Fact]
    public void Sections_ListEverySectionOnceInOrder() =>
        Assert.Equal(
            [ThemeCatalog.ColorsSection, ThemeCatalog.TextSection, ThemeCatalog.GridSection, ThemeCatalog.LayoutSection, ThemeCatalog.ListsSection, ThemeCatalog.ControlsSection],
            ThemeCatalog.Sections);
}
