using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

/// <summary>
/// Artist and album names that lead to the artist or the album, in the real main window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class TextLinkTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task ArtistInTheQueue_Clicked_ShowsOnlyTheirAlbums() => RunAsync(async (window, viewModel) =>
    {
        viewModel.SearchText = "Alpha";
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30);
        await PlayAsync("Beta");
        OffScreen.Flush(window);

        Click(FindLink(window.QueueList, "Beta"));

        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30 && viewModel.Albums.All(album => album.Artist == "Beta"));
        OffScreen.Flush(window);
        Assert.Equal("", viewModel.SearchText);
        Assert.Equal("Beta", viewModel.Pages.Header.Title);
        Assert.True(window.PageHeader.CloseButton.IsVisible);
        Assert.Equal("30 albums", viewModel.AlbumCount);
        Assert.Empty(window.QueueList.SelectedItems);

        // On the artist's page the name is no link any more.
        Assert.False(viewModel.ShowArtistCommand.CanExecute("Beta"));
        Assert.True(viewModel.ShowArtistCommand.CanExecute("Gamma"));

        viewModel.Playlists.ShowLibraryCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 90);
        OffScreen.Flush(window);
        Assert.Equal("Albums", viewModel.Pages.Header.Title);
        Assert.False(window.PageHeader.CloseButton.IsVisible);
    });

    [Fact]
    public Task AlbumInTheQueue_Clicked_OpensItAndLeavesThePage() => RunAsync(async (window, viewModel) =>
    {
        viewModel.ShowArtistCommand.Execute("Alpha");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30);
        var track = await PlayAsync("Beta");
        OffScreen.Flush(window);

        Click(FindLink(window.QueueList, track.Album));

        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
        Assert.Equal(track.AlbumKey, viewModel.AlbumDetails.ShownAlbum!.Album.Key);
        Assert.Equal("Alpha", viewModel.Pages.ShownArtist);
        Assert.Equal(30, viewModel.Albums.Count);
    });

    [Fact]
    public Task AlbumInAPlaylist_Clicked_StaysThere_UntilGoingToTheAlbum() => RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[0];
        await viewModel.Playlists.AddToPlaylistCommand.ExecuteAsync(new PlaylistAddition(null, [album]));
        var playlist = viewModel.Playlists.Items[0];
        await viewModel.Playlists.CommitRenameCommand.ExecuteAsync(playlist);
        viewModel.Playlists.SelectedItem = playlist;
        await LibraryWindow.WaitUntilAsync(() => window.PlaylistTrackList.Items.Count > 0);
        OffScreen.Flush(window);

        // The link is the whole text here, which only acts under the real pointer.
        var link = VisualTreeSearch.FindDescendants<TextBlock>(window.PlaylistTrackList)
            .First(block => block.Text == album.Title && TextLink.GetCommand(block) is not null);
        TextLink.GetCommand(link)!.Execute(TextLink.GetParameter(link));
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
        Assert.Same(album, viewModel.AlbumDetails.ShownAlbum);
        Assert.Same(playlist, viewModel.Playlists.SelectedItem);

        window.PlaylistTrackList.SelectedIndex = 0;
        var menu = window.PlaylistTrackList.ContextMenu!;
        menu.PlacementTarget = window.PlaylistTrackList;
        OffScreen.Flush(window);
        var entry = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Go to album"));
        entry.Command.Execute(entry.CommandParameter);
        Assert.True(viewModel.Pages.IsAlbumsShown);
        Assert.Same(album, viewModel.SelectedAlbum);
    });

    [Fact]
    public Task AlbumPreviewed_WhileAPlaylistIsOpen_LeavesTheGridWhereItWas() => RunAsync(async (window, viewModel) =>
    {
        var scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(window.AlbumGrid)!;
        scroller.ScrollToVerticalOffset(700);
        OffScreen.Flush(window);
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        OffScreen.Flush(window);

        viewModel.PreviewAlbumCommand.Execute(viewModel.Albums[^1].Album.Key);
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
        await Task.Delay(200);
        viewModel.CloseAlbumCommand.Execute(null);
        viewModel.Playlists.ShowLibraryCommand.Execute(null);
        await Task.Delay(200);
        OffScreen.Flush(window);

        Assert.Equal(700, scroller.VerticalOffset, 1);
    });

    [Fact]
    public Task ArtistOnATile_Clicked_LeavesTheAlbumClosed() => RunAsync(async (window, viewModel) =>
    {
        Click(FindLink(window.AlbumGrid, "Alpha"));

        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30);
        Assert.Equal("Alpha", viewModel.Pages.ShownArtist);
        Assert.False(viewModel.AlbumDetails.HasAlbum);
        Assert.Empty(window.AlbumGrid.SelectedItems);
    });

    [Fact]
    public Task ArtistOnATile_ClickedTwice_PlaysNothing() => RunAsync(async (window, viewModel) =>
    {
        var link = FindLink(window.AlbumGrid, "Alpha");
        Click(link);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30);
        OffScreen.Flush(window);

        // Under the pointer there is an album of the new list now.
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.AlbumGrid).First();
        Assert.True(IsPressTaken(tile, clickCount: 2));
        Assert.False(IsPressTaken(tile, clickCount: 1));
        Assert.False(IsPressTaken(tile, clickCount: 2));
    });

    [Fact]
    public Task Artist_FromFarDownTheGrid_StartsAtTheTop() => RunAsync(async (window, viewModel) =>
    {
        var scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(window.AlbumGrid)!;
        scroller.ScrollToVerticalOffset(700);
        OffScreen.Flush(window);
        Assert.Equal(700, scroller.VerticalOffset, 1);

        viewModel.ShowArtistCommand.Execute("Beta");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30);
        OffScreen.Flush(window);

        Assert.Equal(0, scroller.VerticalOffset);
    });

    [Fact]
    public Task ArtistGoneAfterARescan_BringsAllAlbumsBack() => RunAsync(async (window, viewModel) =>
    {
        viewModel.ShowArtistCommand.Execute("Guest");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 1);

        _library.Files.RemoveFile(LibraryWindow.MusicFolder, Path.Join(LibraryWindow.MusicFolder, "Alpha 01", "2.flac"));
        await viewModel.RescanCommand.ExecuteAsync(null);

        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 90);
        Assert.Equal("", viewModel.Pages.ShownArtist);
    });

    [Fact]
    public Task ArtistWithoutAlbums_ShowsThoseWithTheirSongs() => RunAsync(async (_, viewModel) =>
    {
        viewModel.ShowArtistCommand.Execute("Guest");

        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 1);
        Assert.Equal("Alpha", viewModel.Albums[0].Artist);
    });

    [Fact]
    public Task Search_WhileAnArtistIsShown_LooksThroughEverything() => RunAsync(async (_, viewModel) =>
    {
        viewModel.ShowArtistCommand.Execute("Alpha");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30);

        viewModel.SearchText = "Gamma";

        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 30 && viewModel.Albums[0].Artist == "Gamma");
        Assert.Equal("", viewModel.Pages.ShownArtist);
    });

    [Fact]
    public Task SongInTheBar_Clicked_BringsThePanelBack() => RunAsync(async (window, viewModel) =>
    {
        await PlayAsync("Alpha");
        viewModel.Layout.FoldRightPanel();
        OffScreen.Flush(window);
        Assert.True(window.BarSongArea.IsVisible);

        var binding = Assert.IsType<MouseBinding>(Assert.Single(window.BarSongArea.InputBindings));
        Assert.Equal(MouseAction.LeftClick, binding.MouseAction);
        binding.Command.Execute(null);
        OffScreen.Flush(window);

        Assert.True(window.RightPanel.IsVisible);
    });

    private Task RunAsync(Func<MainWindow, MainViewModel, Task> test)
    {
        const string GuestSong = "2.flac";
        return _library.RunAsync(test, library =>
        {
            var file = library.Files.AddFile(LibraryWindow.MusicFolder, $@"Alpha 01\{GuestSong}");
            library.Tags.Tags[file.Path] = new TrackTags
            {
                Title = "Duet",
                Artist = "Guest",
                AlbumArtist = "Alpha",
                Album = "Album 01",
                TrackNumber = 2,
            };
        });
    }

    private async Task<Sabtunes.Core.Domain.Track> PlayAsync(string artist)
    {
        var track = _library.Get<ILibraryRepository>().GetAllTracks().First(candidate => candidate.Artist == artist);
        await _library.Get<PlaybackService>().PlayAsync([track], 0);
        return track;
    }

    private static bool IsPressTaken(UIElement target, int clickCount)
    {
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };

        // Only Windows counts clicks.
        typeof(MouseButtonEventArgs).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(press, clickCount);
        target.RaiseEvent(press);
        return press.Handled;
    }

    private static Run FindLink(DependencyObject list, string text) => VisualTreeSearch.FindDescendants<TextBlock>(list)
        .SelectMany(block => block.Inlines.OfType<Run>())
        .First(run => run.Text == text && TextLink.GetCommand(run) is not null);

    // The general events: WPF raises those of the left button from them, on every element on the way.
    private static void Click(Run target)
    {
        TestKeyboard.WaitForRelease();
        foreach (var routedEvent in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent })
        {
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });
        }
    }
}
