using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

/// <summary>
/// A playlist shown as albums, in the real window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PlaylistAlbumViewTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf) { AlbumsByArtist = new() { ["Alpha"] = 12, ["Beta"] = 12 } };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task AlbumView_ShowsCoversInsteadOfSongs_ForEveryPlaylist() => _library.RunAsync(async (window, viewModel) =>
    {
        var view = await OpenAsync(viewModel, "One", tracks => tracks.Take(3));
        OffScreen.Flush(window);
        Assert.True(window.PlaylistTrackList.IsVisible);
        Assert.False(window.PlaylistAlbumGrid.IsVisible);

        await view.ViewMenu.ToggleAlbumsCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.False(window.PlaylistTrackList.IsVisible);
        Assert.False(window.PlaylistHeader.IsVisible);
        Assert.Equal(3, Tiles(window).Count);

        await OpenAsync(viewModel, "Two", tracks => tracks.Take(5));
        OffScreen.Flush(window);
        Assert.Equal(5, Tiles(window).Count);

        await view.ViewMenu.ToggleAlbumsCommand.ExecuteAsync(null);
        OffScreen.Flush(window);
        Assert.True(window.PlaylistTrackList.IsVisible);
        Assert.Empty(view.Albums.Items);
    });

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public Task AlbumView_FillsThePage_SoThatAlbumsCanBeDroppedAnywhere(int albumCount) => _library.RunAsync(async (window, viewModel) =>
    {
        var view = await OpenAsync(viewModel, "Mine", tracks => tracks.Take(albumCount));
        await view.ViewMenu.ToggleAlbumsCommand.ExecuteAsync(null);
        OffScreen.Flush(window);

        Assert.Equal(window.PlaylistPage.ActualWidth, window.PlaylistAlbumGrid.ActualWidth, tolerance: 1);
        Assert.True(window.PlaylistAlbumGrid.ActualHeight > window.PlaylistPage.ActualHeight / 2);
    });

    [Fact]
    public Task Headers_ShowOnceSorted_WithEnoughAlbums() => _library.RunAsync(async (_, viewModel) =>
    {
        var view = await OpenAsync(viewModel, "All", tracks => tracks);
        await view.ViewMenu.ToggleAlbumsCommand.ExecuteAsync(null);
        Assert.False(view.ViewMenu.CanHaveGroups);
        Assert.Equal([""], Groups(view));

        await view.ViewMenu.SortCommand.ExecuteAsync(view.ViewMenu.SortChoices.Single(choice => choice.Label == "Z–A"));
        Assert.True(view.ViewMenu.CanHaveGroups);
        Assert.Equal(["B", "A"], Groups(view));

        await view.ViewMenu.ToggleGroupsCommand.ExecuteAsync(null);
        Assert.Equal([""], Groups(view));
    });

    [Fact]
    public Task Album_CanBePlayedQueuedDraggedAndRemoved() => _library.RunAsync(async (_, viewModel) =>
    {
        var playback = _library.Get<PlaybackService>();
        var view = await OpenAsync(viewModel, "Mine", tracks => tracks.Take(3));
        await view.ViewMenu.ToggleAlbumsCommand.ExecuteAsync(null);
        var albums = view.Albums.Items;
        var paths = view.Rows.Select(row => row.Track.Path).ToList();

        await view.PlayRowCommand.ExecuteAsync(albums[1]);
        Assert.Equal(paths, playback.Queue.Select(item => item.Track.Path));
        Assert.Equal(paths[1], playback.CurrentTrack?.Path);

        await view.QueueRowsCommand.ExecuteAsync(new object[] { albums[2] });
        Assert.Equal(paths[2], playback.Queue[^1].Track.Path);

        var dragged = await _library.Get<TrackResolver>().ResolveAsync([albums[0]]);
        Assert.Equal(paths[0], Assert.Single(dragged).Path);
        Assert.False(view.DropCommand.CanExecute(new ItemsDrop([albums[0]], 3)));
        Assert.True(view.DropCommand.CanExecute(new ItemsDrop([viewModel.Albums[^1]], 0)));

        await view.RemoveCommand.ExecuteAsync(new object[] { albums[0] });
        await LibraryWindow.WaitUntilAsync(() => view.Albums.Items.Count == 2);
        Assert.Equal(paths.Skip(1), view.Rows.Select(row => row.Track.Path));
    });

    [Fact]
    public Task Album_Clicked_OpensInThePanel_WithoutPushingThePage() => _library.RunAsync(async (window, viewModel) =>
    {
        var view = await OpenAsync(viewModel, "Mine", tracks => tracks.Take(3));
        await view.ViewMenu.ToggleAlbumsCommand.ExecuteAsync(null);
        OffScreen.Flush(window);

        DragItems.GetClickCommand(window.PlaylistAlbumGrid)!.Execute(view.Albums.Items[1]);
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);

        Assert.Equal(view.Albums.Items[1].Key, viewModel.AlbumDetails.ShownAlbum?.Album.Key);
        Assert.Equal(new Thickness(0), window.PlaylistPage.Margin);
        Assert.True(viewModel.Playlists.IsPlaylistShown);
    });

    private async Task<PlaylistViewModel> OpenAsync(MainViewModel viewModel, string name, Func<IEnumerable<Track>, IEnumerable<Track>> pick)
    {
        // One song from each album.
        var songs = pick(_library.Get<ILibraryRepository>().GetAllTracks().DistinctBy(track => track.AlbumKey)).ToList();
        var playlist = await _library.Playlists.CreateAsync(name);
        await _library.Playlists.AddAsync(playlist, songs);
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items.Single(item => item.Playlist.Id == playlist.Id);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == songs.Count);
        return viewModel.Playlists.View;
    }

    private static List<string> Groups(PlaylistViewModel view) => view.Albums.Items.Select(album => album.GroupName).Distinct().ToList();

    private static List<ListViewItem> Tiles(MainWindow window) =>
        OffScreen.Descendants<ListViewItem>(window.PlaylistAlbumGrid).Where(tile => tile.IsVisible).ToList();
}
