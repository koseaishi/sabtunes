using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The library panel on the left of the real main window, and its button.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class LibraryPanelTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Toggle_ClosesAndOpensThePanel_BesideTheAlbums() => RunAsync((window, _) =>
    {
        var width = window.AlbumGrid.ActualWidth;

        window.ToggleLibraryPanel();
        OffScreen.Flush(window);
        Assert.False(window.LibraryPanel.IsVisible);
        Assert.True(window.AlbumGrid.ActualWidth > width);

        window.ToggleLibraryPanel();
        OffScreen.Flush(window);
        Assert.True(window.LibraryPanel.IsVisible);
        Assert.Equal(width, window.AlbumGrid.ActualWidth);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(250)]
    [InlineData(700)]
    [InlineData(1333)]
    public Task Toggle_AgainAndAgain_LeavesTheAlbumsWhereTheyWere(double offset) => RunAsync((window, _) =>
    {
        var grid = window.AlbumGrid;
        var scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(grid)!;
        window.ToggleLibraryPanel();
        OffScreen.Flush(window);
        scroller.ScrollToVerticalOffset(offset);
        OffScreen.Flush(window);
        var header = VisualTreeSearch.FindDescendant<StickyHeader>(grid)!.ActualHeight;
        var first = VisualTreeSearch.FindFirstInView(grid, header)!;
        var album = first.DataContext;
        var top = first.TranslatePoint(default, grid).Y;

        for (var round = 0; round < 4; round++)
        {
            window.ToggleLibraryPanel();
            OffScreen.Flush(window);
            Assert.Equal(top, new GridAnchor(grid).FindVisibleTop(album)!.Value, 1);

            window.ToggleLibraryPanel();
            OffScreen.Flush(window);
            Assert.Equal(offset, scroller.VerticalOffset, 1);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task NewPlaylist_PanelClosed_OpensItToNameThePlaylist() => RunAsync(async (window, viewModel) =>
    {
        window.ToggleLibraryPanel();
        Assert.Equal("Library", window.OpenName.Text);

        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        var item = Assert.Single(viewModel.Playlists.Items);
        Assert.Equal(Visibility.Visible, window.LibraryPanel.Visibility);
        Assert.True(item.IsRenaming);

        item.EditName = "Evening";
        await viewModel.Playlists.CommitRenameCommand.ExecuteAsync(item);
        OffScreen.Flush(window);
        Assert.Equal("Evening", window.OpenName.Text);
    });

    [Fact]
    public Task Cover_DoubleClicked_PlaysThePlaylist() => RunAsync(async (window, viewModel) =>
    {
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks().Take(3).ToList();
        var playlist = await _library.Playlists.CreateAsync();
        await _library.Playlists.AddAsync(playlist, tracks);
        OffScreen.Flush(window);

        var row = (ListBoxItem)window.LibraryPanel.PlaylistList.ItemContainerGenerator.ContainerFromIndex(0);
        var cover = VisualTreeSearch.FindDescendant<SquareBox>(row)!;
        var binding = Assert.IsType<MouseBinding>(Assert.Single(cover.InputBindings));
        Assert.Equal(MouseAction.LeftDoubleClick, binding.MouseAction);
        binding.Command.Execute(binding.CommandParameter);

        await LibraryWindow.WaitUntilAsync(() => viewModel.Queue.Rows.Count == 3 && viewModel.Player.IsPlaying);
        Assert.Equal(tracks.Select(track => track.Title), viewModel.Queue.Rows.Select(queued => queued.Title));
    });

    [Fact]
    public Task Playlists_GetACoverFromTheirSongs_AndLoseItWhenDeleted() => RunAsync(async (window, viewModel) =>
    {
        var updater = _library.Get<PlaylistCoverUpdater>();
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks().Take(3).ToList();
        foreach (var (track, color) in tracks.Zip([Colors.Red, Colors.Lime, Colors.Blue]))
        {
            _library.Get<IThumbnailStore>().Save(track.AlbumKey, TestImages.CreatePng(color));
        }

        var playlist = await _library.Playlists.CreateAsync();
        await updater.Updating;
        var item = Assert.Single(viewModel.Playlists.Items);
        Assert.False(item.HasCover);

        await _library.Playlists.AddAsync(playlist, tracks);
        await updater.Updating;
        var path = item.Cover!.Path;
        Assert.True(File.Exists(path));

        var own = Path.Join(Path.GetTempPath(), Path.GetRandomFileName());
        await File.WriteAllBytesAsync(own, TestImages.CreatePng(Colors.Gold));
        await _library.Playlists.SetPictureAsync(playlist, own);
        await updater.Updating;
        Assert.NotEqual(path, item.Cover!.Path);
        Assert.True(item.HasOwnPicture);

        await viewModel.Playlists.UseSongCoversCommand.ExecuteAsync(item);
        await updater.Updating;
        Assert.Equal(path, item.Cover!.Path);

        // Changed back while the picture is still being drawn.
        await _library.Playlists.SetPictureAsync(playlist, own);
        await _library.Playlists.SetPictureAsync(playlist, null);
        await updater.Updating;
        Assert.Equal(path, item.Cover!.Path);

        await _library.Playlists.DeleteAsync(playlist);
        await updater.Updating;
        Assert.False(File.Exists(path));
        File.Delete(own);
    });

    [Fact]
    public Task Playlist_RightClicked_StaysClosed_AndTheMenuIsForIt() => RunAsync(async (window, viewModel) =>
    {
        await _library.Playlists.CreateAsync("Open");
        await _library.Playlists.CreateAsync("Clicked");
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items[0];
        OffScreen.Flush(window);

        var list = window.LibraryPanel.PlaylistList;
        var cover = VisualTreeSearch.FindDescendant<SquareBox>(list.ItemContainerGenerator.ContainerFromIndex(1))!;
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        cover.RaiseEvent(press);

        // Handled before the row sees it, so the row does not select itself.
        Assert.True(press.Handled);
        Assert.True(list.IsFocused);
        Assert.Same(viewModel.Playlists.Items[0], viewModel.Playlists.SelectedItem);
        Assert.Same(viewModel.Playlists.Items[1], window.LibraryPanel.FindPlaylist(cover));
        Assert.Null(window.LibraryPanel.FindPlaylist(list));

        // Laid out without opening it: an open menu would appear on the screen and take the mouse.
        var menu = list.ContextMenu!;
        menu.PlacementTarget = list;
        menu.DataContext = list.DataContext;
        menu.Tag = viewModel.Playlists.Items[1];
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.Arrange(new Rect(menu.DesiredSize));
        OffScreen.Flush(window);
        Assert.All(menu.Items.OfType<MenuItem>(), entry => Assert.Same(viewModel.Playlists.Items[1], entry.CommandParameter));

        viewModel.Playlists.AskDeleteCommand.Execute(viewModel.Playlists.Items[1]);
        viewModel.Playlists.CancelDeleteCommand.Execute(null);
        Assert.False(viewModel.Playlists.Items[1].IsConfirmingDelete);
    });

    [Fact]
    public Task Playlist_AlbumPlayedMore_TakesOverTheCover() => RunAsync(async (window, viewModel) =>
    {
        var updater = _library.Get<PlaylistCoverUpdater>();
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks().DistinctBy(track => track.AlbumKey).Take(2).ToList();
        foreach (var (track, color) in tracks.Zip([Colors.Red, Colors.Blue]))
        {
            _library.Get<IThumbnailStore>().Save(track.AlbumKey, TestImages.CreatePng(color));
        }

        var playlist = await _library.Playlists.CreateAsync();
        await _library.Playlists.AddAsync(playlist, tracks);
        await updater.Updating;
        var item = Assert.Single(viewModel.Playlists.Items);
        var before = item.Cover!.Path;

        var playback = _library.Get<PlaybackService>();
        await playback.PlayAsync([tracks[1]], 0);
        ((FakeAudioEngine)_library.Get<IAudioEngine>()).SimulateEnd();
        await playback.HandlePlaybackEndedAsync();

        await LibraryWindow.WaitUntilAsync(() => item.Cover!.Path != before);
    });

    [Fact]
    public Task PlaylistGrid_WidePanel_PutsCoversNextToEachOther() => RunAsync(async (window, viewModel) =>
    {
        for (var i = 0; i < 3; i++)
        {
            await _library.Playlists.CreateAsync();
        }

        viewModel.Layout.ResizeLibraryPanel(300 - window.LibraryPanel.ActualWidth);
        OffScreen.Flush(window);
        var places = Places();
        Assert.Equal(places[0].Y, places[1].Y);
        Assert.True(places[1].X > places[0].X);
        Assert.True(places[2].Y > places[0].Y + 60);

        // Through every width at which the scrollbar comes or goes: the layout has to settle each time.
        for (var i = 0; i < 9; i++)
        {
            await _library.Playlists.CreateAsync();
        }

        for (var width = 400; width >= 120; width -= 20)
        {
            viewModel.Layout.ResizeLibraryPanel(width - window.LibraryPanel.ActualWidth);
            OffScreen.Flush(window);
            Assert.Equal(width, window.LibraryPanel.ActualWidth);
        }

        viewModel.Layout.TogglePlaylistGridCommand.Execute(null);
        OffScreen.Flush(window);
        Assert.Single(Places().Select(place => place.X).Distinct());

        List<Point> Places() => VisualTreeSearch.FindDescendants<ListBoxItem>(window.LibraryPanel.PlaylistList)
            .Select(row => row.TranslatePoint(default, window.LibraryPanel)).ToList();
    });

    // The theme, and with it the panel, is shared with the other tests.
    private Task RunAsync(Func<MainWindow, MainViewModel, Task> test) => _library.RunAsync(async (window, viewModel) =>
    {
        try
        {
            await test(window, viewModel);
        }
        finally
        {
            window.ShowLibraryPanel();
            wpf.Themes.Reset(ThemeKeys.PlaylistGrid);
            wpf.Themes.Reset(ThemeKeys.LibraryPanelWidth);
        }
    });
}
