using System.Windows;
using System.Windows.Controls.Primitives;
using Sabtunes.App.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.App;

/// <summary>
/// The panels of the real main window where there is too little room for all of them.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PanelsGridTests(WpfApplicationFixture wpf) : IDisposable
{
    private static readonly string[] WidthKeys = [ThemeKeys.LibraryPanelWidth, ThemeKeys.AlbumPanelWidth, ThemeKeys.RightPanelWidth];

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Theory]
    [InlineData("190", "521", "429")]
    [InlineData("500", "760", "820")]
    public Task SmallestWindow_NothingGoesPastItsEdge(string playlists, string album, string right) => RunWithWidthsAsync(
        [playlists, album, right],
        async (window, viewModel) =>
        {
            window.Width = window.MinWidth;
            window.ShowLibraryPanel();
            AssertInside(window, window.QueueList);

            viewModel.AlbumDetails.OpenCommand.Execute(viewModel.Albums[0]);
            await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
            AssertInside(window, window.QueueList);
            Assert.True(window.AlbumPanel.ActualWidth >= ThemeCatalog.Get(ThemeKeys.AlbumPanelWidth).Minimum);

            // The page over it all must not be wider than the window either.
            viewModel.Pages.NowPlaying.IsQueueUp = true;
            viewModel.Pages.NowPlaying.Open();
            AssertInside(window, window.NowPlayingPage);
            AssertInside(window, window.QueueList);
        });

    [Theory]
    [InlineData("298", "328", "285")]
    [InlineData("500", "760", "820")]
    public Task AlbumOpened_SmallestWindow_LeavesTheOtherPanelsAsTheyAre(string playlists, string album, string right) => RunWithWidthsAsync(
        [playlists, album, right],
        async (window, viewModel) =>
        {
            window.Width = window.MinWidth;
            window.ShowLibraryPanel();
            OffScreen.Flush(window);
            var before = (window.LibraryPanel.ActualWidth, window.RightPanelColumn.ActualWidth);

            viewModel.AlbumDetails.OpenCommand.Execute(viewModel.Albums[0]);
            await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
            AssertInside(window, window.QueueList);

            Assert.Equal(before, (window.LibraryPanel.ActualWidth, window.RightPanelColumn.ActualWidth));
        });

    [Fact]
    public Task WindowWithRoom_PanelsHaveTheWidthsTheyWereGiven() => RunWithWidthsAsync(
        ["200", "400", "400"],
        async (window, viewModel) =>
        {
            window.ShowLibraryPanel();
            viewModel.AlbumDetails.OpenCommand.Execute(viewModel.Albums[0]);
            await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
            foreach (var width in new[] { window.MinWidth, 1600 })
            {
                window.Width = width;
                OffScreen.Flush(window);
            }

            Assert.Equal(200, window.LibraryPanel.ActualWidth, 1);
            Assert.Equal(400, window.AlbumPanel.ActualWidth, 1);
            Assert.Equal(400, window.RightPanelColumn.ActualWidth, 1);
        });

    [Fact]
    public Task Edges_DraggedWithoutRoom_KeepTheWidthsForLater() => RunWithWidthsAsync(
        ["334", "521", "429"],
        async (window, viewModel) =>
        {
            window.Width = window.MinWidth;
            window.ShowLibraryPanel();
            viewModel.AlbumDetails.OpenCommand.Execute(viewModel.Albums[0]);
            await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
            OffScreen.Flush(window);
            var edges = OffScreen.Descendants<ResizeEdge>(window.Panels).Where(edge => edge.Parent == window.Panels).ToList();
            Assert.Equal(3, edges.Count);

            foreach (var (edge, change) in edges.Zip([50d, 50d, -50d]))
            {
                for (var step = 0; step < 4; step++)
                {
                    // The mouse never moves quite straight: some steps go only up or down.
                    edge.RaiseEvent(new DragDeltaEventArgs(change * (step % 2), 1));
                    OffScreen.Flush(window);
                }
            }

            Assert.Equal(["334", "521", "429"], WidthKeys.Select(wpf.Themes.Current.GetValue));

            // Inwards it follows the pointer from where the edge is.
            window.Width = 1450;
            OffScreen.Flush(window);
            var shown = window.AlbumPanel.ActualWidth;
            Assert.InRange(shown, 270, 520);
            edges[1].RaiseEvent(new DragDeltaEventArgs(-8, 0));
            OffScreen.Flush(window);
            Assert.Equal(shown - 8, window.AlbumPanel.ActualWidth, 1);
        });

    private static void AssertInside(MainWindow window, FrameworkElement element)
    {
        OffScreen.Flush(window);
        var bounds = element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));
        Assert.InRange(bounds.Right, 1, window.ActualWidth);
    }

    private Task RunWithWidthsAsync(string[] widths, Func<MainWindow, MainViewModel, Task> test) => _library.RunAsync(async (window, viewModel) =>
    {
        try
        {
            foreach (var (key, width) in WidthKeys.Zip(widths))
            {
                wpf.Themes.Set(key, width);
            }

            await test(window, viewModel);
        }
        finally
        {
            foreach (var key in WidthKeys)
            {
                wpf.Themes.Reset(key);
            }
        }
    });
}
