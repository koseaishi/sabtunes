using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The page with the albums saved to listen to later, and playing a page of albums like a playlist, in the real window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ListenLaterPageTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf)
    {
        AlbumsByArtist = new() { ["Alpha"] = 2, ["Beta"] = 5, ["Gamma"] = 1 },
    };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task SavedAlbums_AreAllOnThePage_UntilRemoved() => _library.RunAsync(async (window, viewModel) =>
    {
        var saved = viewModel.Albums.Skip(1).Take(3).ToList();
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(saved);
        Assert.Empty(viewModel.Playlists.Items);

        await OpenAsync(window, viewModel);
        Assert.Equal(saved, viewModel.Albums);
        Assert.True(viewModel.Pages.IsListenLaterShown);
        Assert.False(viewModel.Pages.IsAllAlbumsShown);
        Assert.Equal("Listen later", viewModel.Pages.Header.Title);
        Assert.Equal("3 albums", window.PageHeader.Summary.Text);

        await viewModel.Tools.RemoveFromListenLaterCommand.ExecuteAsync(saved.Take(1).ToList());
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 2);
        await viewModel.Tools.RemoveFromListenLaterCommand.ExecuteAsync(saved);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 0);
        OffScreen.Flush(window);
        Assert.StartsWith("Nothing saved.", window.PageHeader.Summary.Text, StringComparison.Ordinal);

        window.AlbumsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 8);
        Assert.True(viewModel.Pages.IsAllAlbumsShown);
    });

    [Fact]
    public Task Page_OpenedFromAnArtist_NeverShowsOtherAlbums() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(viewModel.Albums.Take(1).ToList());
        viewModel.ShowArtistCommand.Execute("Beta");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 5);
        var counts = new List<int>();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Albums))
            {
                counts.Add(viewModel.Albums.Count);
            }
        };

        await OpenAsync(window, viewModel);
        await Task.Delay(200);
        Assert.Equal([1], counts);
        Assert.Equal("", viewModel.Pages.ShownArtist);

        viewModel.ShowArtistCommand.Execute("Beta");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 5);
        Assert.False(viewModel.Pages.IsOnListenLater);
        Assert.True(viewModel.Pages.IsArtistsTabLit);
    });

    [Fact]
    public Task Page_StillOpening_DoesNotOverrideWhatIsClickedNext() => _library.RunAsync(async (window, viewModel) =>
    {
        var opening = viewModel.Pages.ShowListenLaterCommand.ExecuteAsync(null);
        window.ArtistsTab.Command.Execute(null);
        await opening;
        Assert.True(viewModel.Pages.IsArtistsShown);
        Assert.False(viewModel.Pages.IsOnListenLater);

        opening = viewModel.Pages.ShowListenLaterCommand.ExecuteAsync(null);
        viewModel.ShowArtistCommand.Execute("Beta");
        await opening;
        Assert.Equal("Beta", viewModel.Pages.ShownArtist);
        Assert.False(viewModel.Pages.IsOnListenLater);
    });

    [Fact]
    public Task Page_LeftWhileStillOpening_LeavesNoMarksOnTheAlbums() => _library.RunAsync(async (window, viewModel) =>
    {
        await SavePlayedAlbumAsync(viewModel);

        var opening = viewModel.Pages.ShowListenLaterCommand.ExecuteAsync(null);
        window.AlbumsTab.Command.Execute(null);
        await opening;

        await LibraryWindow.WaitUntilAsync(() => !viewModel.Albums.Any(album => album.IsPlayed));
        Assert.True(viewModel.Pages.IsAllAlbumsShown);
        Assert.Equal(8, viewModel.Albums.Count);
    });

    [Fact]
    public Task PlayedAlbumHiddenByASearch_CanBeRemovedOnceTheSearchIsCleared() => _library.RunAsync(async (window, viewModel) =>
    {
        await SavePlayedAlbumAsync(viewModel);
        viewModel.SearchText = "Gamma";
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 1);
        await OpenAsync(window, viewModel);
        Assert.Empty(viewModel.Albums);

        viewModel.SearchText = "";

        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 1);
        Assert.True(viewModel.Pages.RemovePlayedCommand.CanExecute(null));
    });

    [Fact]
    public Task Page_OpenedWhileAnAlbumIsSaved_ShowsIt() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);

        var opening = viewModel.Pages.ShowListenLaterCommand.ExecuteAsync(null);
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(viewModel.Albums.Take(2).ToList());
        await opening;

        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.IsListenLaterShown && viewModel.Albums.Count == 2);
        Assert.False(viewModel.Playlists.IsPlaylistShown);
    });

    [Fact]
    public Task PlayedAlbum_IsMarkedOnTheOpenPage_UntilTheCheckMarkIsClicked() => _library.RunAsync(async (window, viewModel) =>
    {
        var playback = _library.Get<PlaybackService>();
        var saved = viewModel.Albums.Take(2).ToList();
        Assert.False(window.PageHeader.RemovePlayedButton.IsVisible);
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(saved);
        await OpenAsync(window, viewModel);
        var shown = viewModel.Albums;
        Assert.True(window.PageHeader.RemovePlayedButton.IsVisible);
        Assert.False(window.PageHeader.RemovePlayedButton.IsEnabled);

        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(saved[0]);
        ((FakeAudioEngine)_library.Get<IAudioEngine>()).SimulateEnd();
        await playback.HandlePlaybackEndedAsync();
        await LibraryWindow.WaitUntilAsync(() => window.PageHeader.RemovePlayedButton.IsEnabled);
        OffScreen.Flush(window);
        Assert.Same(shown, viewModel.Albums);
        Assert.Equal([true, false], saved.Select(album => album.IsPlayed));
        Assert.Equal([saved[0]], MarkedAlbums(window));

        // Elsewhere it is an album like any other.
        window.AlbumsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 8);
        OffScreen.Flush(window);
        Assert.Empty(MarkedAlbums(window));

        await OpenAsync(window, viewModel);
        Assert.Equal([saved[0]], MarkedAlbums(window));
        Press(window.PageHeader.RemovePlayedButton);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 1);
        Assert.Equal([saved[1]], viewModel.Albums);
        Assert.False(viewModel.Pages.HasPlayed);
    });

    [Fact]
    public Task AlbumThatIsNotSaved_GoneTo_LeavesThePage() => _library.RunAsync(async (window, viewModel) =>
    {
        var other = viewModel.Albums[^1];
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(viewModel.Albums.Take(1).ToList());
        await OpenAsync(window, viewModel);

        await viewModel.ShowAlbumCommand.ExecuteAsync(other.Album.Key);

        Assert.True(viewModel.Pages.IsAllAlbumsShown);
        Assert.Same(other, viewModel.SelectedAlbum);
    });

    [Fact]
    public Task Menu_OffersToSaveOrToRemove() => _library.RunAsync(async (window, viewModel) =>
    {
        var entries = window.AlbumGrid.ContextMenu!.Items.OfType<MenuItem>().ToList();
        var save = entries.Single(entry => Equals(entry.Header, "Save to listen later"));
        var remove = entries.Single(entry => Equals(entry.Header, "Remove from listen later"));
        OffScreen.Flush(window);
        Assert.Same(viewModel.Tools.SaveToListenLaterCommand, save.Command);
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (save.Visibility, remove.Visibility));

        await OpenAsync(window, viewModel);
        Assert.Same(viewModel.Tools.RemoveFromListenLaterCommand, remove.Command);
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (save.Visibility, remove.Visibility));
    });

    [Fact]
    public Task PageOfAlbums_PlaysLikeAPlaylist() => _library.RunAsync(async (window, viewModel) =>
    {
        var playback = _library.Get<PlaybackService>();
        OffScreen.Flush(window);
        Press(window.PageHeader.PlayButton);
        await LibraryWindow.WaitUntilAsync(() => playback.Queue.Count == 8 && viewModel.Player.IsPlaying);

        // Its shuffle button only says how it plays the next time; what plays now is another page.
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(viewModel.Albums.Take(3).ToList());
        await OpenAsync(window, viewModel);
        Press(window.PageHeader.ShuffleButton);
        Assert.True(viewModel.Pages.Header.Shuffle.IsOn);
        Assert.False(playback.IsShuffled);
        Assert.Equal(8, playback.Queue.Count);

        Press(window.PageHeader.PlayButton);
        await LibraryWindow.WaitUntilAsync(() => playback.Queue.Count == 3);
        Assert.True(playback.IsShuffled);

        // While the page plays, the button changes the order at once.
        Press(window.PageHeader.ShuffleButton);
        await LibraryWindow.WaitUntilAsync(() => !playback.IsShuffled);
        Assert.False(viewModel.Pages.Header.Shuffle.IsOn);
    });

    // The first one, which is not Gamma's.
    private async Task SavePlayedAlbumAsync(MainViewModel viewModel)
    {
        await viewModel.Tools.SaveToListenLaterCommand.ExecuteAsync(viewModel.Albums.Take(1).ToList());
        var songs = _library.Get<IToListenRepository>();
        Assert.True(songs.MarkPlayed(Assert.Single(songs.GetSongs()).Key));
    }

    private static List<object> MarkedAlbums(MainWindow window) => OffScreen.Descendants<ListViewItem>(window.AlbumGrid)
        .Where(tile => VisualTreeSearch.FindDescendants<TextBlock>(tile).Any(text => text.Text == "\uE73E"))
        .Select(tile => tile.DataContext)
        .ToList();

    private static void Press(Button button) => button.Command.Execute(button.CommandParameter);

    private static async Task OpenAsync(MainWindow window, MainViewModel viewModel)
    {
        window.ListenLaterTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.IsListenLaterShown);
        OffScreen.Flush(window);
    }
}
