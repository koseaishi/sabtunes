using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Sabtunes.App.Theming;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.App;

public sealed partial class ThemeResourcesTests
{
    // Keys the XAML defines for itself rather than getting from the theme.
    private static readonly HashSet<string> LocalKeys = new(StringComparer.Ordinal) { "IconFont" };

    [Fact]
    public void EveryResource_BuildsForEveryBuiltInTheme()
    {
        foreach (var theme in BuiltInThemes.All)
        {
            foreach (var (key, create) in ThemeResources.All)
            {
                Assert.NotNull(create(theme));
            }
        }
    }

    [Fact]
    public void ResourceKeys_AreUnique() =>
        Assert.Equal(ThemeResources.All.Count, ThemeResources.All.Select(resource => resource.Key).Distinct().Count());

    // A DynamicResource with a misspelt key fails silently at run time, so check every key the XAML uses.
    [Theory]
    [InlineData("Themes/Theme.xaml")]
    [InlineData("Views/MainWindow.xaml")]
    [InlineData("Views/CaptionButtons.xaml")]
    public void EveryDynamicResourceKey_IsProvidedByTheTheme(string relativePath)
    {
        var provided = ThemeResources.All.Select(resource => resource.Key).ToHashSet(StringComparer.Ordinal);
        var xaml = File.ReadAllText(Path.Join(AppSourceDirectory(), relativePath));

        var missing = DynamicResourceKey().Matches(xaml)
            .Select(match => match.Groups[1].Value)
            .Where(key => !provided.Contains(key) && !LocalKeys.Contains(key))
            .Distinct()
            .ToList();

        Assert.Empty(missing);
    }

    // The Theme Studio overrides theme keys with fixed values; every key its styles use must be overridden there.
    [Fact]
    public void StudioTheme_OverridesEveryKeyTheSharedStylesUse()
    {
        var shared = File.ReadAllText(Path.Join(AppSourceDirectory(), "Themes/Theme.xaml"));
        var studio = File.ReadAllText(Path.Join(AppSourceDirectory(), "Themes/StudioTheme.xaml"));
        var studioKeys = ResourceKeyDefinition().Matches(studio).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        // Keys only the main window's own styles use (tiles, panels) need not exist in the studio.
        string[] mainWindowOnly = ["TilePadding", "TileCornerRadius", "AlbumGridPadding", "PlayIconFontSize", "PlayButtonSize"];
        var missing = DynamicResourceKey().Matches(shared)
            .Select(match => match.Groups[1].Value)
            .Where(key => !LocalKeys.Contains(key) && !mainWindowOnly.Contains(key) && !studioKeys.Contains(key))
            .Distinct()
            .ToList();

        Assert.Empty(missing);
    }

    private static string AppSourceDirectory([CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Join(Path.GetDirectoryName(testFile)!, "..", "..", "..", "src", "Sabtunes.App"));

    [GeneratedRegex(@"\{DynamicResource\s+([A-Za-z]+)\s*\}")]
    private static partial Regex DynamicResourceKey();

    [GeneratedRegex(@"x:Key=""([A-Za-z]+)""")]
    private static partial Regex ResourceKeyDefinition();
}
