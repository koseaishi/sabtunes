using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.App;

/// <summary>
/// The window hands its two picture loaders, for thumbnails and for full-size covers, down to every image in it.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class AlbumArtTests(WpfApplicationFixture wpf) : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly TemporaryDirectory _directory = new();
    private readonly WeakReferenceMessenger _messenger = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public Task Thumbnail_CoverLoaderArrivesLater_StaysShown() => wpf.RunAsync(async () =>
    {
        var (parent, image) = await ShowThumbnailAsync();

        CoverArt.SetLoader(parent, CreateCoverLoader());

        Assert.NotNull(image.Source);
    });

    [Fact]
    public Task Thumbnail_TakenOutOfTheWindowAndPutBack_IsShownAgain() => wpf.RunAsync(async () =>
    {
        var (parent, image) = await ShowThumbnailAsync();
        CoverArt.SetLoader(parent, CreateCoverLoader());

        parent.Child = null;
        parent.Child = image;

        Assert.NotNull(image.Source);
    });

    [Fact]
    public Task Thumbnail_CoversChangeOnDisk_StaysShown() => wpf.RunAsync(async () =>
    {
        var (parent, image) = await ShowThumbnailAsync();
        CoverArt.SetLoader(parent, CreateCoverLoader());

        _messenger.Send(new ArtworkUpdatedMessage());

        Assert.NotNull(image.Source);
    });

    private CoverImageLoader CreateCoverLoader() =>
        new(new NoCovers(), _messenger, NullLogger<CoverImageLoader>.Instance);

    private async Task<(Border Parent, Image Image)> ShowThumbnailAsync()
    {
        var path = Path.Combine(_directory.Path, "thumbnail.png");
        SavePicture(path);
        var image = new Image();
        var parent = new Border { Child = image };
        AlbumArt.SetLoader(parent, new ThumbnailImageLoader(_messenger, NullLogger<ThumbnailImageLoader>.Instance));
        AlbumArt.SetSource(image, new ThumbnailReference(path));

        var deadline = DateTime.UtcNow + Timeout;
        while (image.Source is null)
        {
            Assert.True(DateTime.UtcNow < deadline, "The thumbnail did not load in time.");
            await Task.Delay(10);
        }

        return (parent, image);
    }

    private static void SavePicture(string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr32, null, new byte[4], 4)));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private sealed class NoCovers : IArtworkReader
    {
        public byte[]? ReadCover(string trackPath) => null;
    }
}
