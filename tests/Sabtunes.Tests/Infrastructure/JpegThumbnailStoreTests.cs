using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.Tests.Infrastructure;

public sealed class JpegThumbnailStoreTests : IDisposable
{
    private const string AlbumKey = "ARTIST\u001FALBUM";

    private readonly TemporaryDirectory _directory = new();
    private readonly JpegThumbnailStore _store;

    public JpegThumbnailStoreTests()
    {
        _store = new JpegThumbnailStore(new StoragePaths(_directory.Path), NullLogger<JpegThumbnailStore>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void GetThumbnailPath_IsShardedByFirstTwoHashCharacters()
    {
        var path = _store.GetThumbnailPath(AlbumKey);

        var fileName = Path.GetFileNameWithoutExtension(path);
        var shard = Path.GetFileName(Path.GetDirectoryName(path));
        Assert.Equal(fileName[..2], shard);
        Assert.Equal(".jpg", Path.GetExtension(path));
        Assert.StartsWith(Path.Join(_directory.Path, "thumbs"), path, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetThumbnailPath_SameKey_ReturnsSamePath()
    {
        Assert.Equal(_store.GetThumbnailPath(AlbumKey), _store.GetThumbnailPath(AlbumKey));
        Assert.NotEqual(_store.GetThumbnailPath(AlbumKey), _store.GetThumbnailPath("OTHER\u001FALBUM"));
    }

    [Fact]
    public void Save_ValidImage_WritesThumbnailAtFixedWidth()
    {
        var result = _store.Save(AlbumKey, CreatePng(width: 800, height: 600));

        Assert.Equal(ThumbnailSaveResult.Saved, result);
        var path = _store.GetThumbnailPath(AlbumKey);
        var frame = BitmapFrame.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Assert.Equal(JpegThumbnailStore.ThumbnailWidth, frame.PixelWidth);
        Assert.Equal(150, frame.PixelHeight);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Theory]
    [InlineData(0x80)]
    [InlineData(0xFF)]
    public void Save_KeepsWhatIsSeeThrough(byte solidity)
    {
        _store.Save(AlbumKey, CreatePng(width: 300, height: 300, solidity));

        var frame = BitmapFrame.Create(new Uri(_store.GetThumbnailPath(AlbumKey)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var pixel = new byte[4];
        new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(100, 100, 1, 1), pixel, 4, 0);
        Assert.Equal(solidity, pixel[3]);
        Assert.Equal(solidity == byte.MaxValue, frame.Decoder is JpegBitmapDecoder);
    }

    [Fact]
    public void Save_InvalidBytes_ReportsUndecodableAndWritesNothing()
    {
        var result = _store.Save(AlbumKey, [1, 2, 3, 4]);

        Assert.Equal(ThumbnailSaveResult.ImageUndecodable, result);
        Assert.False(File.Exists(_store.GetThumbnailPath(AlbumKey)));
    }

    [Fact]
    public void Delete_RemovesExistingThumbnail_AndIgnoresMissingOne()
    {
        _store.Save(AlbumKey, CreatePng(width: 300, height: 300));

        Assert.True(_store.Delete(AlbumKey));
        Assert.False(_store.Delete(AlbumKey));
        Assert.False(File.Exists(_store.GetThumbnailPath(AlbumKey)));
    }

    private static byte[] CreatePng(int width, int height, byte solidity = byte.MaxValue)
    {
        const int BytesPerPixel = 4;
        var pixels = new byte[width * height * BytesPerPixel];
        Array.Fill<byte>(pixels, 0x80);
        for (var i = BytesPerPixel - 1; i < pixels.Length; i += BytesPerPixel)
        {
            pixels[i] = solidity;
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * BytesPerPixel);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
