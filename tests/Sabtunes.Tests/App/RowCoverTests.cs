using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using Sabtunes.App.Messages;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Tests.App;

/// <summary>
/// The album covers beside the songs in the queue and in an open playlist.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class RowCoverTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task QueueAndPlaylist_ShowCovers_AndNewOnesOnceTheyChange() => _library.RunAsync(async (window, viewModel) =>
    {
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks().Take(2).ToList();
        var thumbnails = _library.Get<IThumbnailStore>();
        thumbnails.Save(tracks[0].AlbumKey, TestImages.CreatePng(Colors.Red));

        var playlist = await _library.Playlists.CreateAsync();
        await _library.Playlists.AddAsync(playlist, tracks);
        viewModel.Playlists.SelectedItem = viewModel.Playlists.Items[0];
        await LibraryWindow.WaitUntilAsync(() => viewModel.Playlists.View.Rows.Count == 2);
        await viewModel.Playlists.View.PlayAllCommand.ExecuteAsync(null);

        ListBox[] lists = [window.QueueList, window.PlaylistTrackList];
        foreach (var list in lists)
        {
            await LibraryWindow.WaitUntilAsync(() => ShownColor(window, list, row: 0) is { R: > 200, B: < 50 });
            Assert.Null(ShownColor(window, list, row: 1));
        }

        thumbnails.Save(tracks[0].AlbumKey, TestImages.CreatePng(Colors.Blue));
        _library.Messenger.Send(new ArtworkUpdatedMessage());
        foreach (var list in lists)
        {
            await LibraryWindow.WaitUntilAsync(() => ShownColor(window, list, row: 0) is { R: < 50, B: > 200 });
        }
    });

    // The color of the cover in a row, or null while it shows none.
    private static Color? ShownColor(MainWindow window, ListBox list, int row)
    {
        OffScreen.Flush(window);
        var container = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(row);
        if (VisualTreeSearch.FindDescendant<Image>(container)!.Source is not BitmapSource cover)
        {
            return null;
        }

        var pixel = new byte[4];
        new FormatConvertedBitmap(cover, PixelFormats.Bgr32, null, 0).CopyPixels(new System.Windows.Int32Rect(5, 5, 1, 1), pixel, 4, 0);
        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }
}
