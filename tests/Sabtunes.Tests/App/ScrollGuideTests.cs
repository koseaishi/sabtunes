using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Controls;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

/// <summary>
/// The scroll bar that lights up and the group names beside it, in the real main window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ScrollGuideTests(WpfApplicationFixture wpf) : IDisposable
{
    private const int WheelTurns = 30;

    private readonly LibraryWindow _library = new(wpf)
    {
        AlbumsByArtist = new() { ["Alpha"] = 30, ["Beta"] = 30, ["Gamma"] = 30 },
    };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Wheel_Turned_NamesTheGroupInViewAndThoseToCome_ThenFades() => _library.RunAsync(async (window, viewModel) =>
    {
        var (guide, bar) = Find(window);
        Assert.False(bar.IsLit);

        TurnWheel(window.AlbumGrid);
        await LibraryWindow.WaitUntilAsync(() => guide.Names.Count > 0);
        Assert.True(bar.IsLit);
        Assert.Equal(["A", "B", "G"], guide.Names);
        Assert.Equal("A", guide.Current);

        for (var i = 0; i < WheelTurns; i++)
        {
            TurnWheel(window.AlbumGrid);
        }

        await LibraryWindow.WaitUntilAsync(() => guide.Current == "B");
        await LibraryWindow.WaitUntilAsync(() => !bar.IsLit && guide.Opacity == 0);
    });

    [Fact]
    public Task ScrolledByTheApp_StaysDark() => _library.RunAsync(async (window, viewModel) =>
    {
        var (_, bar) = Find(window);

        VisualTreeSearch.FindDescendant<ScrollViewer>(window.AlbumGrid)!.ScrollToVerticalOffset(700);
        OffScreen.Flush(window);
        await Task.Yield();

        Assert.Equal(700, bar.Value, 1);
        Assert.False(bar.IsLit);
    });

    [Fact]
    public async Task Shade_OneLongNameAmongTheYears_IsOnlyAsWideAsTheYears()
    {
        using var library = new LibraryWindow(wpf)
        {
            AlbumsByArtist = new() { ["Alpha"] = 60 },
            YearOf = number => number > 50 ? 0 : 2000 + (number % 5),
        };
        await library.RunAsync(async (window, viewModel) =>
        {
            var menu = viewModel.Pages.ViewMenu;
            await menu.SortCommand.ExecuteAsync(menu.SortChoices.Single(choice => choice.Label == "9–0"));
            OffScreen.Flush(window);
            var (guide, _) = Find(window);
            TurnWheel(window.AlbumGrid);
            await LibraryWindow.WaitUntilAsync(() => guide.Names.Count == 6 && VisualTreeHelper.GetDrawing(guide) is not null);

            Assert.Contains("Unknown year", guide.Names);
            Assert.InRange(ShadeWidth(VisualTreeHelper.GetDrawing(guide)), 30, 60);
        });
    }

    private static double ShadeWidth(Drawing drawing) => drawing switch
    {
        DrawingGroup group => group.Children.Max(ShadeWidth),
        GeometryDrawing { Geometry: RectangleGeometry shade } => shade.Rect.Width,
        _ => 0,
    };

    // Reads what is drawn: a drawing stays until the next one, whatever the names are by then.
    [Fact]
    public Task Groups_GoneSinceTheLastTime_LeavesNoOldNames() => _library.RunAsync(async (window, viewModel) =>
    {
        var (guide, bar) = Find(window);
        TurnWheel(window.AlbumGrid);
        await LibraryWindow.WaitUntilAsync(() => VisualTreeHelper.GetDrawing(guide) is not null);
        await LibraryWindow.WaitUntilAsync(() => !bar.IsLit);

        window.AlbumGrid.Items.GroupDescriptions.Clear();
        OffScreen.Flush(window);
        TurnWheel(window.AlbumGrid);
        await LibraryWindow.WaitUntilAsync(() => bar.IsLit);
        OffScreen.Flush(window);

        Assert.Null(VisualTreeHelper.GetDrawing(guide));
    });

    [Fact]
    public Task Panels_HaveNoScrollBar_UntilAVeryLongQueueIsScrolled() => _library.RunAsync(async (window, viewModel) =>
    {
        Assert.Equal(ScrollBarVisibility.Hidden, window.NowPlayingScroller.VerticalScrollBarVisibility);
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks();
        await _library.Get<PlaybackService>().PlayAsync(tracks.Take(2).ToList(), 0);
        OffScreen.Flush(window);
        var bar = BarOf(window.QueueList);
        TurnWheel(window.QueueList);
        OffScreen.Flush(window);
        Assert.False(bar.IsShown);

        await _library.Get<PlaybackService>().PlayAsync(tracks, 0);
        OffScreen.Flush(window);
        Assert.False(bar.IsShown);

        TurnWheel(window.QueueList);
        await LibraryWindow.WaitUntilAsync(() => bar.IsShown);
        await LibraryWindow.WaitUntilAsync(() => !bar.IsShown && bar.Opacity == 0);
    });

    private static (ScrollGuide Guide, GuidedScrollBar Bar) Find(MainWindow window) => (
        VisualTreeSearch.FindDescendant<ScrollGuide>(window.AlbumGrid)!,
        BarOf(window.AlbumGrid));

    private static GuidedScrollBar BarOf(ItemsControl list) =>
        VisualTreeSearch.FindDescendants<GuidedScrollBar>(list).First(bar => bar.Orientation == Orientation.Vertical);

    private static void TurnWheel(ItemsControl list)
    {
        var scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(list)!;
        foreach (var routedEvent in new[] { Mouse.PreviewMouseWheelEvent, Mouse.MouseWheelEvent })
        {
            scroller.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -Mouse.MouseWheelDeltaForOneLine) { RoutedEvent = routedEvent });
        }
    }
}
