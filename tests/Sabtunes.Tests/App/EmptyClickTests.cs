using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>
/// Clicks beside the albums, and right clicks on them.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class EmptyClickTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task EmptyClick_AfterABox_UnselectsAndLeavesThePanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var open = await OpenAsync(window, viewModel);
        SelectWithBox(window.AlbumGrid, new Point(window.AlbumGrid.ActualWidth, window.AlbumGrid.ActualHeight));
        Assert.True(window.AlbumGrid.SelectedItems.Count > 1);

        ClickEmptySpace(window.AlbumGrid);

        Assert.Empty(window.AlbumGrid.SelectedItems);
        Assert.Same(open, viewModel.AlbumDetails.ShownAlbum);
        Assert.False(viewModel.IsSelectingOnly);

        // Nothing is selected any more, and the panel still has to close.
        viewModel.CloseAlbumCommand.Execute(null);
        Assert.False(viewModel.AlbumDetails.HasAlbum);
    });

    [Fact]
    public Task EmptyClick_AfterABoxOverOneAlbum_UnselectsIt() => _library.RunAsync((window, _) =>
    {
        OffScreen.Flush(window);
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.AlbumGrid).First();
        var corner = tile.TranslatePoint(new Point(5, 5), window.AlbumGrid);
        SelectWithBox(window.AlbumGrid, corner + new Vector(5, 5), corner);
        Assert.Single(window.AlbumGrid.SelectedItems);

        ClickEmptySpace(window.AlbumGrid);

        Assert.Empty(window.AlbumGrid.SelectedItems);
        return Task.CompletedTask;
    });

    [Fact]
    public Task EmptyClick_WithOneClickedAlbum_UnselectsItAndLeavesThePanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var open = await OpenAsync(window, viewModel);

        ClickEmptySpace(window.AlbumGrid);

        Assert.Empty(window.AlbumGrid.SelectedItems);
        Assert.Same(open, viewModel.AlbumDetails.ShownAlbum);
        Assert.True(viewModel.AlbumDetails.HasAlbum);
    });

    [Fact]
    public Task ClickElsewhere_UnselectsExceptInTheAlbumPanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var open = await OpenAsync(window, viewModel);

        Click(window.AlbumTrackList);
        Assert.Same(open, Assert.Single(window.AlbumGrid.SelectedItems.Cast<object>()));

        Click(window.QueuePanel);
        Assert.Empty(window.AlbumGrid.SelectedItems);
        Assert.Same(open, viewModel.AlbumDetails.ShownAlbum);
    });

    [Fact]
    public Task RightClick_PanelClosed_SelectsWithoutOpening() => _library.RunAsync((window, viewModel) =>
    {
        OffScreen.Flush(window);
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.AlbumGrid).First();

        RightPress(tile);

        Assert.Same(tile.DataContext, Assert.Single(window.AlbumGrid.SelectedItems.Cast<object>()));
        Assert.Null(viewModel.AlbumDetails.ShownAlbum);
        Assert.False(viewModel.IsSelectingOnly);

        Click(tile);
        Assert.Same(tile.DataContext, viewModel.AlbumDetails.ShownAlbum);
        return Task.CompletedTask;
    });

    [Fact]
    public Task RightClick_AnotherAlbumOpen_LeavesThatOneOpen() => _library.RunAsync(async (window, viewModel) =>
    {
        var open = await OpenAsync(window, viewModel);
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.AlbumGrid).First(item => item.DataContext != open);

        RightPress(tile);

        Assert.Same(tile.DataContext, viewModel.SelectedAlbum);
        Assert.Same(open, viewModel.AlbumDetails.ShownAlbum);
    });

    private static async Task<AlbumTileViewModel> OpenAsync(MainWindow window, MainViewModel viewModel)
    {
        var album = viewModel.Albums[1];
        window.AlbumGrid.SelectedItem = album;
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum && viewModel.AlbumDetails.ShownAlbum == album);
        OffScreen.Flush(window);
        return album;
    }

    private static void SelectWithBox(ListBox list, Point end, Point start = default)
    {
        TestKeyboard.WaitForRelease();
        BoxSelection.Begin(list, start, captureMouse: false);
        BoxSelection.Update(list, end);
        BoxSelection.End(list);
    }

    private static void ClickEmptySpace(ListBox list) => Click(list);

    private static void RightPress(UIElement target)
    {
        foreach (var routedEvent in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent })
        {
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = routedEvent });
        }
    }

    // The general events: WPF raises those of the left button from them, on every element on the way.
    private static void Click(UIElement target)
    {
        TestKeyboard.WaitForRelease();
        foreach (var routedEvent in new[] { Mouse.PreviewMouseDownEvent, Mouse.PreviewMouseUpEvent })
        {
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });
        }
    }
}
