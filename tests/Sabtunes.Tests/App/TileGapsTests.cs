using System.Windows.Controls;
using Sabtunes.App.Controls;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>
/// The gaps between covers in a row that is not quite full.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class TileGapsTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Theory]
    [InlineData(230, 100, 10)]
    [InlineData(272, 100, 24)]
    [InlineData(275, 100, 0)]
    [InlineData(100, 100, 0)]
    [InlineData(80, 100, 0)]
    [InlineData(double.PositiveInfinity, 100, 0)]
    public void Find_SharesTheSpareWidth_UnlessThereIsTooMuch(double width, double tileWidth, double expected) =>
        Assert.Equal(expected, TileGaps.Find(width, tileWidth));

    [Fact]
    public Task AlbumGrid_AtAnyWidth_KeepsTilesTogether() => _library.RunAsync((window, _) =>
    {
        var layouts = new HashSet<bool>();
        for (var width = 1500; width >= 1000; width -= 20)
        {
            window.Width = width;
            OffScreen.Flush(window);

            var places = VisualTreeSearch.FindDescendants<ListViewItem>(window.AlbumGrid)
                .Select(tile => (Place: tile.TranslatePoint(default, window.AlbumGrid), tile.ActualWidth))
                .GroupBy(tile => Math.Round(tile.Place.Y))
                .OrderBy(row => row.Key)
                .First()
                .OrderBy(tile => tile.Place.X)
                .ToList();
            Assert.True(places.Count > 1);
            var gap = places[1].Place.X - places[0].Place.X - places[0].ActualWidth;
            Assert.InRange(gap, -1, TileGaps.Largest + 1);
            layouts.Add(gap > 1);
        }

        // Shared out at some widths, kept on the left at others.
        Assert.Equal(2, layouts.Count);
        return Task.CompletedTask;
    });
}
