using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Sabtunes.App.Controls;
using Sabtunes.App.Views;
using WpfToolkit.Controls;

namespace Sabtunes.Tests.App;

/// <summary>
/// The album grid's tiles on their way to new places, in the real main window off screen.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class AlbumGridGlideTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task AlbumPanel_OpeningAndClosing_TilesGlideFromWhereTheyWere() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[2];
        await AssertTilesGlideAsync(window, () => viewModel.SelectedAlbum = album);
        await AssertTilesGlideAsync(window, () => viewModel.CloseAlbumCommand.Execute(null));
    });

    [Fact]
    public Task AlbumPanel_Opening_TilesSetOffOneAfterTheOther() => _library.RunAsync(async (window, viewModel) =>
    {
        // Tall enough for several tiles to stay in view all the way.
        window.Height += window.PageHeader.ActualHeight;
        OffScreen.Flush(window);
        var before = DrawnTiles.PlacesIn(window);
        var frames = await AssertTilesGlideAsync(window, () => viewModel.SelectedAlbum = viewModel.Albums[2]);

        // When each tile that moved was first seen away from its old place, in the order of the new places.
        var departures = before.Keys
            .Where(item => frames.All(frame => frame.ContainsKey(item)) && (frames[^1][item] - before[item]).Length > 50)
            .OrderBy(item => Math.Round(frames[^1][item].Y))
            .ThenBy(item => frames[^1][item].X)
            .Select(item => frames.FindIndex(frame => (frame[item] - before[item]).Length > 5))
            .ToList();
        Assert.True(departures.Count > 2);
        Assert.True(departures[^1] > departures[0], "The tiles set off together.");
        Assert.DoesNotContain(departures.Zip(departures.Skip(1)), pair => pair.Second < pair.First - 1);
    });

    [Fact]
    public Task AlbumPanel_Opening_TilesPushedOutOfViewVanishOnTheWay() => _library.RunAsync(async (window, viewModel) =>
    {
        var grid = window.AlbumGrid;
        var vanished = new HashSet<object>();
        void OnRendering(object? sender, EventArgs e)
        {
            foreach (var tile in OffScreen.Descendants<ListViewItem>(grid))
            {
                var content = (UIElement)VisualTreeHelper.GetChild(tile, 0);
                if (content.Opacity == 0 && tile.TranslatePoint(default, grid).Y >= grid.ActualHeight)
                {
                    vanished.Add(tile.DataContext);
                }
            }
        }

        CompositionTarget.Rendering += OnRendering;
        try
        {
            await AssertTilesGlideAsync(window, () => viewModel.SelectedAlbum = viewModel.Albums[2]);
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        Assert.NotEmpty(vanished);
    });

    [Fact]
    public Task PanelEdges_WhileDragged_LetTheTilesFollow() => _library.RunAsync((window, _) =>
    {
        var style = window.FindResource("ColumnResizeThumbStyle");
        var edges = OffScreen.Descendants<Thumb>(window).Where(thumb => thumb.Style == style).ToList();
        Assert.Equal(3, edges.Count);
        foreach (var edge in edges)
        {
            edge.RaiseEvent(new DragStartedEventArgs(0, 0));
            Assert.True(window.AlbumGrid.IsFollowingDrag);

            edge.RaiseEvent(new DragCompletedEventArgs(0, 0, canceled: false));
            Assert.False(window.AlbumGrid.IsFollowingDrag);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task WidthDragged_TilesChangingRowsStillGlide() => _library.RunAsync(async (window, viewModel) =>
    {
        window.AlbumGrid.IsFollowingDrag = true;

        await AssertTilesGlideAsync(window, () => viewModel.SelectedAlbum = viewModel.Albums[2]);
    });

    [Fact]
    public Task WidthDragged_TilesMovingTogetherTakeTheirTime() => _library.RunAsync(async (window, _) =>
    {
        window.AlbumGrid.IsFollowingDrag = true;
        for (var width = 1500; width >= 1000; width -= 10)
        {
            var spacing = FindSpacing();
            window.Width = width;
            window.UpdateLayout();
            if (FindSpacing() != spacing && DrawnTiles.LargestShift(window.AlbumGrid) is > 10 and < 100)
            {
                // Right behind the mouse they would be there after two or three frames.
                var clock = Stopwatch.StartNew();
                await LibraryWindow.WaitUntilAsync(() => DrawnTiles.LargestShift(window.AlbumGrid) == 0);
                Assert.True(clock.ElapsedMilliseconds >= 100, $"It took {clock.ElapsedMilliseconds} ms.");
                return;
            }

            await LibraryWindow.WaitUntilAsync(() => DrawnTiles.LargestShift(window.AlbumGrid) == 0);
        }

        Assert.Fail("The spacing never changed.");

        SpacingMode FindSpacing() => VisualTreeSearch.FindDescendant<TilePanel>(window.AlbumGrid)!.SpacingMode;
    });

    [Fact]
    public Task RightPanel_FoldingAndComingBack_TilesGlideFromWhereTheyWere() => _library.RunAsync(async (window, viewModel) =>
    {
        await AssertTilesGlideAsync(window, viewModel.Layout.FoldRightPanel);
        await AssertTilesGlideAsync(window, () => viewModel.Layout.UnfoldRightPanelCommand.Execute(null));
    });

    [Fact]
    public Task AlbumPanel_ClosedWhileTilesGlide_TheyTurnAroundWithoutAJump() => _library.RunAsync(async (window, viewModel) =>
    {
        viewModel.SelectedAlbum = viewModel.Albums[2];
        await Task.Delay(150);
        Assert.NotEqual(0, DrawnTiles.LargestShift(window.AlbumGrid));

        await AssertTilesGlideAsync(window, () => viewModel.CloseAlbumCommand.Execute(null));
    });

    // Every tile in view starts where it was, passes through places in between and ends at rest.
    private static async Task<List<Dictionary<object, Point>>> AssertTilesGlideAsync(MainWindow window, Action change)
    {
        var grid = window.AlbumGrid;
        var before = DrawnTiles.PlacesIn(window);
        var width = grid.ActualWidth;
        var frames = new List<Dictionary<object, Point>>();

        // Right here rather than once the frame is drawn: two frames can follow each other at once, and the first of
        // them would be missed.
        void OnRendering(object? sender, EventArgs e)
        {
            if (grid.ActualWidth != width)
            {
                frames.Add(DrawnTiles.PlacesIn(window));
            }
        }

        CompositionTarget.Rendering += OnRendering;
        try
        {
            change();
            await LibraryWindow.WaitUntilAsync(() => frames.Count > 0 && DrawnTiles.LargestShift(grid) == 0);

            // For the last frame to be recorded as well.
            await Task.Delay(100);
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        var kept = before.Keys.Where(frames[0].ContainsKey).ToList();
        Assert.NotEmpty(kept);
        var total = kept.Where(frames[^1].ContainsKey).Max(item => (frames[^1][item] - before[item]).Length);
        var firstStep = kept.Max(item => (frames[0][item] - before[item]).Length);
        Assert.True(total > 50, $"The tiles only moved {total}.");
        // Without a glide it would be all the way.
        Assert.True(firstStep < total / 2, $"The tiles jumped {firstStep} of {total}.");
        Assert.Equal(0, DrawnTiles.LargestShift(grid));
        Assert.All(OffScreen.Descendants<ListViewItem>(grid), tile => Assert.Equal(1, ((UIElement)VisualTreeHelper.GetChild(tile, 0)).Opacity));

        // How many there are depends on the computer, so this does not ask for more than a few on the way.
        var framesOnTheWay = frames.Count(frame => kept.Any(item => frame.TryGetValue(item, out var place)
            && frames[^1].TryGetValue(item, out var end)
            && (place - before[item]).Length > 5
            && (place - end).Length > 5));
        Assert.True(framesOnTheWay > 3, $"The tiles were on their way for only {framesOnTheWay} frames.");
        return frames;
    }
}
