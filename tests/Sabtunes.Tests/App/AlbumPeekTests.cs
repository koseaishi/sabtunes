using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Library;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// Looking into albums while Shift is held, in the real main window. The pointer is made up.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class AlbumPeekTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task ShiftReleased_PanelWasClosed_ClosesItAgain() => _library.RunAsync(async (window, viewModel) =>
    {
        await PeekAsync(window, viewModel, viewModel.Albums[2]);
        Assert.Null(viewModel.SelectedAlbum);

        ReleaseShift(window);

        Assert.False(viewModel.AlbumDetails.HasAlbum);
    });

    [Fact]
    public Task ShiftReleased_AlbumWasOpen_ShowsThatAgain() => _library.RunAsync(async (window, viewModel) =>
    {
        viewModel.SelectedAlbum = viewModel.Albums[0];
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
        await PeekAsync(window, viewModel, viewModel.Albums[2]);

        ReleaseShift(window);

        Assert.Same(viewModel.Albums[0], viewModel.AlbumDetails.ShownAlbum);
        Assert.Same(viewModel.Albums[0], viewModel.SelectedAlbum);
    });

    // Looked at another album, or at the whole of the same one.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ShiftReleased_PartOfAnAlbumWasOpen_ShowsOnlyThatPartAgain(int peeked)
    {
        using var library = new LibraryWindow(wpf) { SongsPerAlbum = 3 };
        await library.RunAsync(async (window, viewModel) =>
        {
            var details = viewModel.AlbumDetails;
            var album = viewModel.Albums[0];
            var song = library.Get<ILibraryRepository>().GetAlbumTracks(album.AlbumId)[1];
            await details.ShowPartCommand.ExecuteAsync(new AlbumPart(album, [song.Path]));
            window.AlbumPeek.PointAt(viewModel.Albums[peeked], default);
            await LibraryWindow.WaitUntilAsync(() => details.Tracks.Count == 3);

            ReleaseShift(window);

            await LibraryWindow.WaitUntilAsync(() => details.Tracks.Count == 1);
            Assert.Equal(song.Path, details.Tracks[0].Track.Path);
            Assert.Same(album, details.ShownAlbum);
        });
    }

    [Fact]
    public Task ShiftReleased_BeforeTheAlbumLoaded_NeverOpens() => _library.RunAsync(async (window, viewModel) =>
    {
        window.AlbumPeek.PointAt(viewModel.Albums[2], default);
        ReleaseShift(window);

        await Task.WhenAll(viewModel.AlbumDetails.ShowPartCommand.ExecutionTask ?? Task.CompletedTask, Task.Delay(100));

        Assert.False(viewModel.AlbumDetails.HasAlbum);
    });

    [Fact]
    public Task PanelOpened_AnotherAlbumSlidUnderThePointer_IsIgnoredUntilItMoves() => _library.RunAsync(async (window, viewModel) =>
    {
        await PeekAsync(window, viewModel, viewModel.Albums[2]);

        window.AlbumPeek.PointAt(viewModel.Albums[1], new Point(5, 5));
        Assert.Same(viewModel.Albums[2], viewModel.AlbumDetails.ShownAlbum);

        window.AlbumPeek.PointAt(viewModel.Albums[1], new Point(100, 0));
        Assert.Same(viewModel.Albums[1], viewModel.AlbumDetails.ShownAlbum);
    });

    [Fact]
    public Task Click_WhilePeeking_SelectsTheAlbumAndKeepsItOpen() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[2];
        await PeekAsync(window, viewModel, album);
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.AlbumGrid).First(item => item.DataContext == album);

        tile.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        ReleaseShift(window);

        Assert.Same(album, viewModel.AlbumDetails.ShownAlbum);
        Assert.Same(album, Assert.Single(window.AlbumGrid.SelectedItems.Cast<object>()));
    });

    [Fact]
    public Task RightClick_WhilePeeking_DoesNotKeepItOpen() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[2];
        await PeekAsync(window, viewModel, album);
        var tile = VisualTreeSearch.FindDescendants<ListBoxItem>(window.AlbumGrid).First(item => item.DataContext == album);

        tile.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        ReleaseShift(window);

        Assert.False(viewModel.AlbumDetails.HasAlbum);
    });

    [Fact]
    public Task ShiftReleased_AfterAScanReplacedTheAlbums_StillClosesThePanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[2];
        await PeekAsync(window, viewModel, album);
        var added = _library.Files.AddFile(LibraryWindow.MusicFolder, @"New\1.flac");
        _library.Tags.Tags[added.Path] = new TrackTags { Title = "Song", Artist = "Zeta", AlbumArtist = "Zeta", Album = "New", TrackNumber = 1 };
        await viewModel.RescanCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => !ReferenceEquals(viewModel.AlbumDetails.ShownAlbum, album));

        ReleaseShift(window);

        Assert.False(viewModel.AlbumDetails.HasAlbum);
    });

    private static async Task PeekAsync(MainWindow window, MainViewModel viewModel, AlbumTileViewModel album)
    {
        window.AlbumPeek.PointAt(album, default);
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum && viewModel.AlbumDetails.Title == album.Title);
        OffScreen.Flush(window);
    }

    private static void ReleaseShift(MainWindow window) => window.RaiseEvent(
        new KeyEventArgs(new FakeKeyboard(), PresentationSource.FromVisual(window)!, 0, Key.LeftShift) { RoutedEvent = Keyboard.PreviewKeyUpEvent });
}
