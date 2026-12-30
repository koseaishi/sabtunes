using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>
/// The tile that stands for a missing cover, which must not show through a see-through one.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class CoverFrameTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Covers_WhereverShown_HaveTheTileBehindThemOnlyWhileMissing() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        await viewModel.AlbumDetails.ShowCommand.ExecuteAsync(viewModel.Albums[0]);
        viewModel.Pages.NowPlaying.OpenCompact();
        await LibraryWindow.WaitUntilAsync(() => window.CompactPlayer.IsVisible);
        OffScreen.Flush(window);

        var covers = VisualTreeSearch.FindDescendants<Image>(window).Where(image => image.Name.EndsWith("Cover", StringComparison.Ordinal)).ToList();
        var names = covers.Select(cover => cover.Name).ToHashSet();
        Assert.Superset(new HashSet<string> { "TileCover", "RowCover", "Cover", "NowPlayingCover", "AlbumPanelCover" }, names);
        foreach (var cover in covers)
        {
            // No load still under way may change the picture.
            AlbumArt.SetSource(cover, null);
            CoverArt.SetTrackPath(cover, null);
            cover.Source = null;
            OffScreen.Flush(window);
            Assert.True(HasTileBehind(cover), $"{cover.Name} is missing, and there is no tile.");

            cover.Source = new DrawingImage();
            OffScreen.Flush(window);
            Assert.False(HasTileBehind(cover), $"{cover.Name} has the tile behind it.");
        }
    });

    // Around the cover, or beside it in the same grid.
    private static bool HasTileBehind(Image cover)
    {
        var parent = VisualTreeHelper.GetParent(cover);
        var around = parent as Border ?? VisualTreeHelper.GetParent(parent) as Border;
        var beside = (parent as Panel)?.Children.OfType<Border>().Where(border => border.Visibility == Visibility.Visible) ?? [];
        return beside.Append(around).Any(border => border?.Background is SolidColorBrush { Color.A: > 0 });
    }
}
