using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>
/// The length of the album grid, which must be right before everything in it has been in view once.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class TileGroupSizesTests(WpfApplicationFixture wpf) : IDisposable
{
    private const double Step = 400;

    // Groups of very different sizes, which is what makes a guess from the first few wrong.
    private readonly LibraryWindow _library = new(wpf)
    {
        AlbumsByArtist = Enumerable.Range('A', 26).ToDictionary(letter => $"{(char)letter}lpha", letter => 1 + (letter * 7 % 11 * 5)),
    };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Grid_ScrolledForTheFirstTime_KeepsItsLength() => _library.RunAsync((window, _) =>
    {
        AssertKeepsItsLength(window);
        return Task.CompletedTask;
    });

    // As with recent years: as long as all groups are alike, WPF takes the rest to be so too.
    [Fact]
    public Task Grid_SmallGroupsFirst_KeepsItsLength()
    {
        _library.AlbumsByArtist = Enumerable.Range('A', 26)
            .ToDictionary(letter => $"{(char)letter}lpha", letter => letter < 'K' ? 2 : 40);
        return _library.RunAsync((window, _) =>
        {
            AssertKeepsItsLength(window);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Grid_Narrower_KeepsItsLength() => _library.RunAsync((window, _) =>
    {
        window.Width -= 260;
        OffScreen.Flush(window);

        AssertKeepsItsLength(window);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Grid_LargerTiles_KeepsItsLength() => _library.RunAsync((window, _) =>
    {
        var size = (Size)window.AlbumGrid.FindResource("AlbumTileSize");
        window.AlbumGrid.Resources["AlbumTileSize"] = new Size(size.Width + 40, size.Height + 40);
        OffScreen.Flush(window);

        AssertKeepsItsLength(window);
        return Task.CompletedTask;
    });

    private static void AssertKeepsItsLength(MainWindow window)
    {
        var scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(window.AlbumGrid)!;
        var length = scroller.ExtentHeight;
        Assert.True(length > 10 * scroller.ViewportHeight);
        for (var offset = 0d; offset < scroller.ScrollableHeight; offset += Step)
        {
            scroller.ScrollToVerticalOffset(offset);
            OffScreen.Flush(window);
            Assert.Equal(length, scroller.ExtentHeight, 1);
        }
    }
}
