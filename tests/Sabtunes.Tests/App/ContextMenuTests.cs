using System.Windows;
using System.Windows.Controls;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Tests.App;

/// <summary>
/// The right-click menus of the album and song lists in the real main window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ContextMenuTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Menus_EveryEntryBindsToACommand() => _library.RunAsync((window, _) =>
    {
        ListBox[] lists = [window.AlbumGrid, window.AlbumTrackList, window.PlaylistTrackList, window.QueueList];
        foreach (var list in lists)
        {
            foreach (var item in BuildMenu(list).Items.OfType<MenuItem>())
            {
                var isHandledInCode = item.HasItems || item.ItemsSource is not null || item.Header is "New playlist from these";
                Assert.True(isHandledInCode || item.Command is not null, $"{list.Name}: '{item.Header}' does nothing.");
            }
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task Menus_NewPlaylistFromThese_OnlyForSongsOrSeveralAlbums() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        await _library.Playlists.AddAsync(viewModel.Playlists.View.Playlist!, _library.Get<ILibraryRepository>().GetAllTracks().Take(2).ToList());
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == 2);
        var list = window.PlaylistTrackList;
        var entry = NewPlaylistEntry(list)!;

        list.UnselectAll();
        OffScreen.Flush(window);
        Assert.Equal(Visibility.Collapsed, entry.Visibility);

        list.SelectedIndex = 0;
        OffScreen.Flush(window);
        Assert.Equal(Visibility.Visible, entry.Visibility);

        Assert.NotNull(NewPlaylistEntry(window.AlbumTrackList));
        Assert.NotNull(NewPlaylistEntry(window.QueueList));

        var forAlbums = NewPlaylistEntry(window.AlbumGrid)!;
        foreach (var (selected, expected) in new[] { (0, Visibility.Collapsed), (1, Visibility.Collapsed), (2, Visibility.Visible) })
        {
            window.AlbumGrid.UnselectAll();
            foreach (var album in viewModel.Albums.Take(selected))
            {
                window.AlbumGrid.SelectedItems.Add(album);
            }

            OffScreen.Flush(window);
            Assert.Equal(expected, forAlbums.Visibility);
        }
    });

    private static MenuItem? NewPlaylistEntry(ListBox list) =>
        BuildMenu(list).Items.OfType<MenuItem>().SingleOrDefault(item => item.Header is "New playlist from these");

    // Laid out without opening it: an open menu would appear on the screen and take the mouse.
    private static ContextMenu BuildMenu(ListBox list)
    {
        var menu = list.ContextMenu!;
        menu.PlacementTarget = list;
        menu.DataContext = list.DataContext;
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
        return menu;
    }
}
