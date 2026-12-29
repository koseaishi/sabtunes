using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

/// <summary>
/// The view menu at the top right of the pages, in the real window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ViewMenuTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf)
    {
        AlbumsByArtist = new() { ["Alpha"] = 25, ["Beta"] = 3 },
    };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task PageWithFewAlbums_HasNoHeaders_UnlessWanted() => _library.RunAsync(async (window, viewModel) =>
    {
        var menu = viewModel.Pages.ViewMenu;
        Assert.Equal(["A", "B"], Groups(viewModel));

        viewModel.ShowArtistCommand.Execute("Beta");
        OffScreen.Flush(window);
        Assert.Equal([""], Groups(viewModel));
        Assert.DoesNotContain(HeaderTexts(window), text => text == "B");

        await menu.ToggleFewGroupsCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => Groups(viewModel).SequenceEqual(["B"]));
        OffScreen.Flush(window);
        Assert.Contains(HeaderTexts(window), text => text == "B");

        await menu.ToggleGroupsCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => Groups(viewModel).SequenceEqual([""]));
    });

    [Fact]
    public Task Order_ForOnePageOnly_LeavesTheOthers() => _library.RunAsync(async (window, viewModel) =>
    {
        var menu = viewModel.Pages.ViewMenu;
        viewModel.ShowArtistCommand.Execute("Beta");
        await menu.ToggleOwnCommand.ExecuteAsync(null);
        Assert.True(menu.IsOwn);
        await SortAsync(menu, "Z–A");

        window.AlbumsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 28);
        Assert.False(menu.IsOwn);
        Assert.Equal("A–Z", Picked(menu));
        Assert.Equal("Alpha", viewModel.Albums[0].Artist);

        await SortAsync(menu, "Z–A");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums[0].Artist == "Beta");
    });

    [Fact]
    public Task Button_OpensTheMenuOfItsPage() => _library.RunAsync(async (window, viewModel) =>
    {
        var button = window.PageHeader.ViewMenu;
        button.OpenButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        OffScreen.Flush(window);
        Assert.True(button.Menu.IsOpen);
        Assert.False(window.ArtistGrid.ViewMenu.Menu.IsOpen);
        Assert.False(button.OpenButton.IsHitTestVisible);
        Assert.Equal(["A–Z", "Z–A", "0–9", "9–0", "Format"], button.SortList.Items.OfType<SortChoice>().Select(choice => choice.Label));

        Assert.Equal("Changes count for all pages with albums and artists.", button.OnlyHere.ToolTip);

        // The menu closes with its page.
        window.ArtistsTab.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 2);
        OffScreen.Flush(window);
        Assert.False(button.Menu.IsOpen);
        Assert.Equal("2 artists", viewModel.Pages.ArtistCount);
        Assert.True(window.ArtistGrid.ViewMenu.IsVisible);
        Assert.Contains(viewModel.Pages.ViewMenu.SortChoices, choice => choice.Hint == "By number of albums, most first");
    });

    [Fact]
    public Task Playlist_Sorted_PlaysAsShown_AndKeepsItsOwnOrder() => _library.RunAsync(async (window, viewModel) =>
    {
        var playback = _library.Get<PlaybackService>();
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks();
        var beta = tracks.First(track => track.Artist == "Beta");
        var alpha = tracks.First(track => track.Artist == "Alpha");
        var playlist = await _library.Playlists.CreateAsync("Mine");
        await _library.Playlists.AddAsync(playlist, [beta, alpha]);
        var item = Assert.Single(viewModel.Playlists.Items);
        viewModel.Playlists.SelectedItem = item;
        var view = viewModel.Playlists.View;
        await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == 2);
        OffScreen.Flush(window);
        Assert.True(window.PlaylistPageHeader.ViewMenu.IsVisible);
        Assert.Equal("Own order", Picked(view.ViewMenu));

        await SortAsync(view.ViewMenu, "A–Z");
        Assert.Equal(["Alpha", "Beta"], view.Rows.Select(row => row.Artist));
        Assert.Equal(["1", "2"], view.Rows.Select(row => row.Number));
        Assert.False(view.DropCommand.CanExecute(new ItemsDrop([view.Rows[0]], 2, null)));

        // Also from the list of playlists.
        await viewModel.Playlists.PlayCommand.ExecuteAsync(item);
        Assert.Equal([alpha.Path, beta.Path], playback.Queue.Select(queued => queued.Track.Path));

        await viewModel.Playlists.QueueCommand.ExecuteAsync(item);
        Assert.Equal([alpha.Path, beta.Path], playback.Queue.Skip(2).Select(queued => queued.Track.Path));

        await view.RemoveCommand.ExecuteAsync(view.Rows[0]);
        await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == 1);
        Assert.Equal("Beta", view.Rows[0].Artist);

        await view.DropCommand.ExecuteAsync(new ItemsDrop([viewModel.Albums.First(album => album.Artist == "Alpha")], 0, null));
        await LibraryWindow.WaitUntilAsync(() => view.Rows.Count == 2);
        await SortAsync(view.ViewMenu, "Own order");
        Assert.Equal(["Beta", "Alpha"], view.Rows.Select(row => row.Artist));
    });

    [Fact]
    public Task Playlist_Deleted_TakesItsViewAlong() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        var item = Assert.Single(viewModel.Playlists.Items);
        await viewModel.Playlists.View.ViewMenu.ToggleOwnCommand.ExecuteAsync(null);
        Assert.True(_library.Get<PageViewService>().HasOwn(PageKeys.Playlist(item.Playlist.Id)));

        await viewModel.Playlists.ConfirmDeleteCommand.ExecuteAsync(item);

        Assert.False(_library.Get<PageViewService>().HasOwn(PageKeys.Playlist(item.Playlist.Id)));
    });

    [Fact]
    public Task Formats_HideTheOtherAlbums_UntilOneOfThemIsGoneTo() => _library.RunAsync(
        async (window, viewModel) =>
        {
            var menu = viewModel.Pages.ViewMenu;
            var button = window.PageHeader.ViewMenu;
            button.OpenButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            OffScreen.Flush(window);
            Assert.Equal(
                ["Any format", "Lossless", "Lossy", "FLAC", "MP3"],
                button.FormatList.Items.OfType<FormatChoice>().Select(choice => choice.Label));
            Assert.False(menu.IsFiltered);

            await PickFormatAsync(menu, "Lossy");
            await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 1);
            Assert.True(menu.IsFiltered);
            Assert.Equal("Lossy", menu.FormatChoices.Single(choice => choice.IsPicked).Label);

            // Artists too, and Beta's page is empty instead of being left for all albums.
            window.ArtistsTab.Command.Execute(null);
            await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 1);
            Assert.Equal(("Alpha", "1 album"), (viewModel.Pages.Artists[0].Name, viewModel.Pages.Artists[0].AlbumCount));
            await viewModel.ShowArtistCommand.ExecuteAsync("Beta");
            await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 0);
            await RescanWithoutAsync(viewModel, "Alpha 02");
            Assert.Equal("Beta", viewModel.Pages.ShownArtist);

            // An artist who is gone has no page to stay on.
            viewModel.Pages.ShownArtist = "Gone";
            await RescanWithoutAsync(viewModel, "Alpha 03");
            Assert.Equal("", viewModel.Pages.ShownArtist);

            var hidden = _library.Get<ILibraryRepository>().GetAlbums().First(album => album.AlbumArtist == "Beta");
            await viewModel.ShowAlbumCommand.ExecuteAsync(hidden.Key);
            Assert.Equal(hidden.Key, viewModel.SelectedAlbum?.Album.Key);
            Assert.Equal(26, viewModel.Albums.Count);
            Assert.False(menu.IsFiltered);
        },
        AddFormats);

    [Fact]
    public Task FormatOrder_NamesTheFormats_AndLeavesArtistsByName() => _library.RunAsync(
        async (window, viewModel) =>
        {
            var menu = viewModel.Pages.ViewMenu;

            await SortAsync(menu, "Format");
            await LibraryWindow.WaitUntilAsync(() => Groups(viewModel).SequenceEqual(["FLAC", "MP3"]));

            window.ArtistsTab.Command.Execute(null);
            await LibraryWindow.WaitUntilAsync(() => viewModel.Pages.Artists.Count == 2);
            Assert.Equal(["Alpha", "Beta"], viewModel.Pages.Artists.Select(artist => artist.Name));
            Assert.Equal("A–Z", Picked(menu));
            Assert.DoesNotContain(menu.SortChoices, choice => choice.Label == "Format");
        },
        AddFormats);

    // One album is MP3, all others are FLAC.
    private static void AddFormats(LibraryWindow library)
    {
        library.Tags.FormatOf = path => path.Contains("Alpha 01", StringComparison.Ordinal) ? AudioFormats.Mp3 : AudioFormats.Flac16;
    }

    private Task RescanWithoutAsync(MainViewModel viewModel, string albumFolder)
    {
        _library.Files.RemoveFile(LibraryWindow.MusicFolder, Path.Join(LibraryWindow.MusicFolder, albumFolder, "1.flac"));
        return viewModel.RescanCommand.ExecuteAsync(null);
    }

    private static Task PickFormatAsync(ViewMenuViewModel menu, string label) =>
        menu.PickFormatsCommand.ExecuteAsync(menu.FormatChoices.Single(choice => choice.Label == label));

    private static List<string> Groups(MainViewModel viewModel) => viewModel.Albums.Select(album => album.GroupName).Distinct().ToList();

    private static string Picked(ViewMenuViewModel menu) => menu.SortChoices.Single(choice => choice.IsPicked).Label;

    private static IEnumerable<string> HeaderTexts(MainWindow window) =>
        OffScreen.Descendants<TextBlock>(window.AlbumGrid).Where(text => text.IsVisible).Select(text => text.Text);

    private static Task SortAsync(ViewMenuViewModel menu, string label) =>
        menu.SortCommand.ExecuteAsync(menu.SortChoices.Single(choice => choice.Label == label));
}
