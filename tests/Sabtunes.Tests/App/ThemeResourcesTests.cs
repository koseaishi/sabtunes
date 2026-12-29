using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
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
    public void AccentHover_BuiltInThemes_StandsOutFromTheTextAndTheAccent()
    {
        var create = ThemeResources.All.Single(resource => resource.Key == "AccentHoverBrush").Create;
        foreach (var theme in BuiltInThemes.All)
        {
            var hover = ((SolidColorBrush)create(theme)).Color;

            Assert.True(Distance(hover, ThemeResources.ToColor(theme.GetColor(ThemeKeys.TextColor))) > 40, theme.Name);
            Assert.True(Distance(hover, ThemeResources.ToColor(theme.GetColor(ThemeKeys.AccentColor))) > 20, theme.Name);
        }

        static int Distance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
    }

    [Theory]
    [InlineData("True", 429, Visibility.Visible, Visibility.Collapsed)]
    [InlineData("False", 0, Visibility.Collapsed, Visibility.Visible)]
    public void RightPanel_ShowsEitherItselfOrTheSongInTheBar(string isShown, double width, Visibility panel, Visibility barSong)
    {
        var theme = Theme.Default.With(ThemeKeys.RightPanelWidth, "429").With(ThemeKeys.ShowRightPanel, isShown);
        object Create(string key) => ThemeResources.All.Single(resource => resource.Key == key).Create(theme);

        Assert.Equal(new GridLength(width), Create("RightPanelWidth"));
        Assert.Equal(panel, Create("RightPanelVisibility"));
        Assert.Equal(barSong, Create("BarSongVisibility"));
    }

    // The song, the 36 px arrow and the bar's 12 px edge take the panel's place.
    [Theory]
    [InlineData("330", "130", 282)]
    [InlineData("820", "130", 512)]
    [InlineData("820", "400", 242)]
    public void BarSongWidth_FollowsThePanelWidth_UpToALimit(string panelWidth, string volumeWidth, double expected)
    {
        var theme = Theme.Default.With(ThemeKeys.RightPanelWidth, panelWidth).With(ThemeKeys.VolumeWidth, volumeWidth);

        Assert.Equal(expected, ThemeResources.All.Single(resource => resource.Key == "BarSongWidth").Create(theme));
    }

    [Theory]
    [InlineData("4", "0", 8, 0)]
    [InlineData("12", "8", 32, 1)]
    public void SeekTrack_IsAsThickAsBothVolumeBars(string barHeight, string gap, double expectedHeight, double expectedCorner)
    {
        var theme = Theme.Default.With(ThemeKeys.SliderTrackHeight, barHeight).With(ThemeKeys.VolumeMeterGap, gap);
        object Create(string key) => ThemeResources.All.Single(resource => resource.Key == key).Create(theme);

        Assert.Equal(expectedHeight, Create("SeekTrackHeight"));
        Assert.Equal(new CornerRadius(expectedCorner), Create("SeekTrackCornerRadius"));
        Assert.True((double)Create("SeekBarHeight") >= expectedHeight);
    }

    [Theory]
    [InlineData("20", "16", -6)]
    [InlineData("10", "16", -8)]
    [InlineData("20", "4", -4)]
    public void AlbumButtonsMargin_LinesUpThePlayIconWithTheTrackNumbers_WithoutLeavingThePanel(string iconSize, string panelPadding, double expected)
    {
        var theme = Theme.Default.With(ThemeKeys.IconSize, iconSize).With(ThemeKeys.PanelPadding, panelPadding);

        var margin = (Thickness)ThemeResources.All.Single(resource => resource.Key == "AlbumButtonsMargin").Create(theme);

        Assert.Equal(expected, margin.Left);
    }

    [Fact]
    public void ResourceKeys_AreUnique() =>
        Assert.Equal(ThemeResources.All.Count, ThemeResources.All.Select(resource => resource.Key).Distinct().Count());

    // A DynamicResource with a misspelt key fails silently at run time, so check every key the XAML uses.
    [Theory]
    [InlineData("Themes/Theme.xaml")]
    [InlineData("Views/MainWindow.xaml")]
    [InlineData("Views/CaptionButtons.xaml")]
    [InlineData("Views/LibraryPanel.xaml")]
    [InlineData("Views/PlaylistColumns.xaml")]
    [InlineData("Views/Tags/TagEditorWindow.xaml")]
    [InlineData("Views/Settings/SettingsWindow.xaml")]
    [InlineData("Views/Settings/LibraryPage.xaml")]
    [InlineData("Views/Settings/LastFmPage.xaml")]
    [InlineData("Views/Settings/HotkeysPage.xaml")]
    [InlineData("Views/Settings/AppearancePage.xaml")]
    [InlineData("Views/ThemePreview.xaml")]
    [InlineData("Views/Settings/GeneralPage.xaml")]
    [InlineData("Views/Settings/SetupPage.xaml")]
    [InlineData("Views/Settings/SetupWindow.xaml")]
    public void EveryDynamicResourceKey_IsProvidedByTheTheme(string relativePath)
    {
        var provided = ThemeResources.All.Select(resource => resource.Key)
            .Concat([PreferenceApplier.LikesVisibilityKey, PreferenceApplier.StarsVisibilityKey])
            .ToHashSet(StringComparer.Ordinal);
        var xaml = File.ReadAllText(Path.Join(AppSourceDirectory(), relativePath));

        var missing = DynamicResourceKey().Matches(xaml)
            .Select(match => match.Groups[1].Value)
            .Where(key => !provided.Contains(key) && !LocalKeys.Contains(key))
            .Distinct()
            .ToList();

        Assert.Empty(missing);
    }

    // The artists' texts stay when the albums' are turned off.
    [Fact]
    public void ArtistTiles_AlbumTextsOff_KeepRoomForTheirOwn()
    {
        var theme = Theme.Default;
        var bare = theme
            .With(ThemeKeys.GridShowTitle, ThemeCatalog.FormatToggle(false))
            .With(ThemeKeys.GridShowSubtitle, ThemeCatalog.FormatToggle(false));

        Assert.Equal(TileSize("ArtistTileSize", theme), TileSize("ArtistTileSize", bare));
        Assert.True(TileSize("AlbumTileSize", bare).Height < TileSize("ArtistTileSize", bare).Height);
    }

    private static Size TileSize(string key, Theme theme) =>
        (Size)ThemeResources.All.Single(resource => resource.Key == key).Create(theme);

    // The Theme Studio overrides theme keys with fixed values; every key its styles use must be overridden there.
    [Fact]
    public void StudioTheme_OverridesEveryKeyTheSharedStylesUse()
    {
        var shared = File.ReadAllText(Path.Join(AppSourceDirectory(), "Themes/Theme.xaml"));
        var studio = File.ReadAllText(Path.Join(AppSourceDirectory(), "Themes/StudioTheme.xaml"));
        var studioKeys = ResourceKeyDefinition().Matches(studio).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        // Keys only the main window's own styles use (tiles, panels) need not exist in the studio.
        string[] mainWindowOnly =
        [
            "TilePadding", "TileCornerRadius", "AlbumGridPadding", "PlayIconFontSize", "PlayButtonSize",
            "GroupHeaderFontSize", "GroupHeaderMargin",
        ];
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
