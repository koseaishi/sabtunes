using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class PanelLayoutViewModelTests
{
    [Fact]
    public void ResizeQueue_StoresTheHeightAsAShareWhateverItWasBefore()
    {
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes, new NowPlayingPageViewModel(new UserSettingsService(new InMemoryUserSettingsStore())));

        layout.ResizeQueue(queueHeight: 600, sharedHeight: 800);
        Assert.Equal(75, themes.Current.GetNumber(ThemeKeys.QueueShare));

        layout.ResizeQueue(queueHeight: 200, sharedHeight: 800);
        Assert.Equal(25, themes.Current.GetNumber(ThemeKeys.QueueShare));
    }

    [Fact]
    public void FoldRightPanel_ComesBackWithTheSameWidth()
    {
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes, new NowPlayingPageViewModel(new UserSettingsService(new InMemoryUserSettingsStore())));
        themes.Set(ThemeKeys.RightPanelWidth, "500");

        layout.FoldRightPanel();
        Assert.False(themes.Current.GetToggle(ThemeKeys.ShowRightPanel));

        layout.UnfoldRightPanelCommand.Execute(null);
        Assert.True(themes.Current.GetToggle(ThemeKeys.ShowRightPanel));
        Assert.Equal(500, themes.Current.GetNumber(ThemeKeys.RightPanelWidth));
    }

    [Fact]
    public void DraggingFarPastTheNarrowest_FoldsAndKeepsTheWidthFromBeforeTheDrag()
    {
        const double FarPast = 150;
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes, new NowPlayingPageViewModel(new UserSettingsService(new InMemoryUserSettingsStore())));
        themes.Set(ThemeKeys.RightPanelWidth, "500");

        layout.BeginRightPanelResize();
        Assert.False(layout.IsDraggedToFold(FarPast));

        layout.WidenRightPanel(-1000, roomForCover: 0, shownWidth: 500);
        Assert.False(layout.IsDraggedToFold(20));
        Assert.True(layout.IsDraggedToFold(FarPast));
        var preview = layout.PreviewFoldAfterDrag();
        layout.FoldRightPanelAfterDrag();
        Assert.Equal(themes.Current.Values, preview.Values);

        Assert.False(themes.Current.GetToggle(ThemeKeys.ShowRightPanel));
        Assert.Equal(500, themes.Current.GetNumber(ThemeKeys.RightPanelWidth));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void MovePlaylistEdges_HardlyAnyRoom_NeverJumpOrGoTheOtherWay(int distance)
    {
        var widths = new PlaylistColumnWidths(Title: 31, Album: 47, Plays: 100, Length: 56);
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes, new NowPlayingPageViewModel(new UserSettingsService(new InMemoryUserSettingsStore())));

        layout.MovePlaylistAlbumEdge(widths, distance);
        var album = themes.Current.GetNumber(ThemeKeys.PlaylistAlbumShare) / 100 * (widths.Title + widths.Album);
        Assert.InRange((widths.Album - album) * distance, -0.01, 1.01);

        layout.MovePlaylistPlaysEdge(widths, distance);
        var plays = themes.Current.GetNumber(ThemeKeys.PlaylistPlaysWidth);
        Assert.InRange((widths.Plays - plays) * distance, 0, 1);
    }

    [Fact]
    public void MovePlaylistEdges_NoRoomForTheTitle_KeepTheStoredShare()
    {
        var widths = new PlaylistColumnWidths(Title: 0, Album: 0, Plays: 180, Length: 60);
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes, new NowPlayingPageViewModel(new UserSettingsService(new InMemoryUserSettingsStore())));

        layout.MovePlaylistAlbumEdge(widths, 20);
        layout.MovePlaylistPlaysEdge(widths, 20);

        Assert.True(themes.Current.HasSameValues(Theme.Default));
    }

    [Fact]
    public void MovePlaylistLengthEdge_OnlyTradesWidthWithThePlays()
    {
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes, new NowPlayingPageViewModel(new UserSettingsService(new InMemoryUserSettingsStore())));

        layout.MovePlaylistLengthEdge(new PlaylistColumnWidths(Title: 300, Album: 200, Plays: 100, Length: 60), -20);

        Assert.Equal(80, themes.Current.GetNumber(ThemeKeys.PlaylistPlaysWidth));
        Assert.Equal(80, themes.Current.GetNumber(ThemeKeys.PlaylistLengthWidth));
        Assert.Equal(Theme.Default.GetNumber(ThemeKeys.PlaylistAlbumShare), themes.Current.GetNumber(ThemeKeys.PlaylistAlbumShare));
    }

    private static ThemeService CreateThemes()
    {
        var themes = new ThemeService(new InMemoryThemeStore(), TimeProvider.System, NullLogger<ThemeService>.Instance);
        themes.Initialize();
        return themes;
    }
}
