using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.Core.Appearance;

public sealed class ThemeTests
{
    [Fact]
    public void Constructor_FillsMissingValuesWithDefaultsAndDropsUnknownKeys()
    {
        var theme = new Theme("Mine", new Dictionary<string, string>
        {
            [ThemeKeys.AccentColor] = "#112233",
            ["color.doesNotExist"] = "#FFFFFF",
        });

        Assert.Equal("#112233", theme.GetValue(ThemeKeys.AccentColor));
        Assert.Equal(ThemeCatalog.Get(ThemeKeys.WindowColor).DefaultValue, theme.GetValue(ThemeKeys.WindowColor));
        Assert.False(theme.Values.ContainsKey("color.doesNotExist"));
        Assert.Equal(ThemeCatalog.Parameters.Count, theme.Values.Count);
    }

    [Fact]
    public void Constructor_BlankName_UsesDefaultName() => Assert.Equal(Theme.DefaultName, new Theme("  ").Name);

    [Fact]
    public void Default_IsBlueThroughout()
    {
        Assert.Equal(Theme.Default.GetColor(ThemeKeys.AccentColor), Theme.Default.GetColor(ThemeKeys.SliderFillColor));
        Assert.Equal(nameof(SoundPictureColors.Blue), Theme.Default.GetValue(ThemeKeys.SoundPictureColors));
    }

    [Fact]
    public void With_ChangesOneValueAndLeavesTheOriginal()
    {
        var changed = Theme.Default.With(ThemeKeys.GridArtSize, "200");

        Assert.Equal(200, changed.GetNumber(ThemeKeys.GridArtSize));
        Assert.Equal(ThemeCatalog.Get(ThemeKeys.GridArtSize).DefaultValue, Theme.Default.GetValue(ThemeKeys.GridArtSize));
    }

    [Fact]
    public void With_SameValue_ReturnsSameInstance() =>
        Assert.Same(Theme.Default, Theme.Default.With(ThemeKeys.GridArtSize, Theme.Default.GetValue(ThemeKeys.GridArtSize)));

    [Fact]
    public void With_UnknownKey_Throws() =>
        Assert.Throws<KeyNotFoundException>(() => Theme.Default.With("nope", "1"));

    [Fact]
    public void HasSameValues_IgnoresName()
    {
        Assert.True(Theme.Default.WithName("Other").HasSameValues(Theme.Default));
        Assert.False(Theme.Default.With(ThemeKeys.GridArtSize, "200").HasSameValues(Theme.Default));
    }

    [Fact]
    public void BuiltInThemes_HaveUniqueNamesAndValidValues()
    {
        var names = BuiltInThemes.All.Select(theme => theme.Name).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Same(Theme.Default, BuiltInThemes.All[0]);
        Assert.NotNull(BuiltInThemes.Find("saberkratia"));
    }
}
