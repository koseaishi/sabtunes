using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.App;

/// <summary>
/// Pinning albums and playlists to the top bar of the real main window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class PinsTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf)
    {
        AlbumsByArtist = new() { ["Alpha"] = 2, ["Beta"] = 3 },
    };

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Albums_Pinned_OpenFromTheBar_AndUnpin() => _library.RunAsync(async (window, viewModel) =>
    {
        var pins = viewModel.Pins;
        var album = viewModel.Albums[1];
        Assert.False(pins.UnpinCommand.CanExecute(album));

        await pins.PinCommand.ExecuteAsync(new[] { viewModel.Albums[0], album });
        OffScreen.Flush(window);
        Assert.Equal(2, Buttons(window).Count);
        Assert.False(pins.PinCommand.CanExecute(album));

        // From an artist's page, whose albums do not include it.
        viewModel.ShowArtistCommand.Execute("Beta");
        await LibraryWindow.WaitUntilAsync(() => viewModel.Albums.Count == 3);
        Press(Buttons(window)[1]);
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
        Assert.Equal(album.Album.Key, viewModel.AlbumDetails.ShownAlbum!.Album.Key);

        await pins.UnpinCommand.ExecuteAsync(album);
        OffScreen.Flush(window);
        Assert.Single(Buttons(window));
    });

    [Fact]
    public Task Playlist_Pinned_OpensFromTheBar_AndGoesWhenDeleted() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        var playlist = viewModel.Playlists.Items[0];
        await viewModel.Playlists.CommitRenameCommand.ExecuteAsync(playlist);
        await viewModel.Pins.PinCommand.ExecuteAsync(playlist);
        viewModel.Playlists.ShowLibraryCommand.Execute(null);
        OffScreen.Flush(window);
        Assert.False(playlist.IsOpen);

        Press(Assert.Single(Buttons(window)));
        Assert.Same(playlist, viewModel.Playlists.SelectedItem);
        Assert.True(playlist.IsOpen);

        await viewModel.Playlists.ConfirmDeleteCommand.ExecuteAsync(playlist);
        var settings = _library.Get<UserSettingsService>();
        await LibraryWindow.WaitUntilAsync(() => settings.Current.Pins.Count == 0);
        OffScreen.Flush(window);
        Assert.Empty(Buttons(window));
    });

    [Fact]
    public Task Pin_OfAnAlbumNotInTheLibrary_IsKeptButNotShown() => _library.RunAsync(async (window, viewModel) =>
    {
        var settings = _library.Get<UserSettingsService>();
        settings.Update(current => current with { Pins = [new Pin(PinKind.Album, "elsewhere")] });

        await viewModel.Pins.PinCommand.ExecuteAsync(viewModel.Albums[0]);
        OffScreen.Flush(window);

        Assert.Single(Buttons(window));
        Assert.Equal(2, settings.Current.Pins.Count);
    });

    [Fact]
    public Task PinnedAlbum_Renamed_StaysInTheBarUnderItsNewName() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[0];
        await viewModel.Pins.PinCommand.ExecuteAsync(album);
        var path = _library.Get<ILibraryRepository>().GetAlbumTracks(album.AlbumId)[0].Path;
        _library.Tags.Tags[path] = _library.Tags.Tags[path] with { Album = "Renamed" };

        await viewModel.RescanCommand.ExecuteAsync(new List<object> { album });

        await LibraryWindow.WaitUntilAsync(() => viewModel.Pins.Items is [AlbumTileViewModel { Title: "Renamed" }]);
        OffScreen.Flush(window);
        Press(Assert.Single(Buttons(window)));
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.ShownAlbum?.Title == "Renamed");
    });

    [Fact]
    public Task MorePinsThanFit_ShowsTheNewest_AndTheWheelMovesThem()
    {
        _library.AlbumsByArtist = new() { ["Alpha"] = 40 };
        return _library.RunAsync(async (window, viewModel) =>
        {
            await viewModel.Pins.PinCommand.ExecuteAsync(viewModel.Albums.ToList());
            OffScreen.Flush(window);
            var scroller = window.PinBar.Scroller;
            Assert.True(scroller.ScrollableWidth > 0);
            Assert.Equal(scroller.ScrollableWidth, scroller.HorizontalOffset, 1);
            Assert.True(window.PinBar.ActualWidth < window.ActualWidth);

            VisualTreeSearch.FindDescendant<Button>(scroller)!.RaiseEvent(
                new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, Mouse.MouseWheelDeltaForOneLine) { RoutedEvent = Mouse.PreviewMouseWheelEvent });
            OffScreen.Flush(window);
            Assert.True(scroller.HorizontalOffset < scroller.ScrollableWidth);
        });
    }

    [Fact]
    public Task Menus_OfferToPinOrToUnpin() => _library.RunAsync(async (window, viewModel) =>
    {
        window.AlbumGrid.SelectedItem = viewModel.Albums[0];
        Assert.Equal("Pin to top bar", Offered(window, viewModel));

        await viewModel.Pins.PinCommand.ExecuteAsync(viewModel.Albums[0]);
        Assert.Equal("Unpin from top bar", Offered(window, viewModel));

        window.AlbumGrid.SelectedItem = viewModel.Albums[1];
        Assert.Equal("Pin to top bar", Offered(window, viewModel));
    });

    private static string Offered(MainWindow window, MainViewModel viewModel)
    {
        var menu = window.AlbumGrid.ContextMenu!;
        menu.PlacementTarget = window.AlbumGrid;
        viewModel.Pins.RefreshCommands();
        OffScreen.Flush(window);
        return (string)menu.Items.OfType<MenuItem>()
            .Single(item => item.Header is string header && header.Contains("top bar", StringComparison.Ordinal) && item.IsEnabled)
            .Header;
    }

    private static void Press(Button button) => button.Command.Execute(button.CommandParameter);

    private static List<Button> Buttons(MainWindow window) => VisualTreeSearch.FindDescendants<Button>(window.PinBar).ToList();
}
