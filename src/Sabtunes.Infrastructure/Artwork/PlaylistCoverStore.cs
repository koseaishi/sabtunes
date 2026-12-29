using System.Globalization;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Draws the user's own picture, or up to seven album thumbnails as a <see cref="FibonacciSpiral"/>, and stores it as
/// <c>playlist-covers\&lt;playlist&gt;-&lt;hash&gt;.jpg</c>. The hash is that of the covers in it, so a changed cover or
/// order gives a new file, and an unchanged one is never drawn twice.
/// </summary>
internal sealed partial class PlaylistCoverStore : IPlaylistCoverStore
{
    // An eighth square would be smaller than the smallest ones can be recognized at.
    internal const int MaxCovers = 7;

    // Part of the file name's hash. Raise it when covers are drawn differently, so old files are not used again.
    private const byte DrawingVersion = 3;

    private const int JpegQuality = 90;
    private const int HashHexLength = 32;
    private const double Dpi = 96;

    private static readonly PixelFormat Pixels = PixelFormats.Bgr32;
    private static readonly int BytesPerPixel = Pixels.BitsPerPixel / 8;

    private readonly string _root;
    private readonly IThumbnailStore _thumbnails;
    private readonly ILogger<PlaylistCoverStore> _logger;

    public PlaylistCoverStore(StoragePaths paths, IThumbnailStore thumbnails, ILogger<PlaylistCoverStore> logger)
    {
        _root = paths.PlaylistCoverRoot;
        _thumbnails = thumbnails;
        _logger = logger;
    }

    public string? GetOrCreate(long playlistId, string? ownPicture, IReadOnlyList<string> albumKeys)
    {
        ArgumentNullException.ThrowIfNull(albumKeys);

        try
        {
            var covers = ownPicture is not null && TryRead(ownPicture) is { } own ? [own] : ReadUniqueCovers(albumKeys, MaxCovers).Select(album => album.Cover).ToList();
            if (covers.Count == 0)
            {
                Delete(playlistId);
                return null;
            }

            var path = Path.Join(_root, FilePrefix(playlistId) + HashOf(covers) + ".jpg");
            if (!File.Exists(path))
            {
                WriteAtomically(path, Draw(covers.Select(cover => cover.Image).ToList()));
            }

            DeleteAllExcept(playlistId, path);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || ImageDecoding.IsDecodeFailure(ex))
        {
            LogDrawFailed(playlistId, ex.Message);
            return null;
        }
    }

    public IReadOnlyList<string> PickAlbums(IReadOnlyList<string> albumKeys, int count)
    {
        ArgumentNullException.ThrowIfNull(albumKeys);
        return ReadUniqueCovers(albumKeys, count).Select(album => album.Key).ToList();
    }

    public void Delete(long playlistId) => DeleteAllExcept(playlistId, keep: null);

    // Singles and editions of one album often share a picture, so covers are compared by content.
    private List<(string Key, Cover Cover)> ReadUniqueCovers(IReadOnlyList<string> albumKeys, int count)
    {
        var albums = new List<(string Key, Cover Cover)>(count);
        foreach (var key in albumKeys)
        {
            var path = _thumbnails.GetThumbnailPath(key);
            if (File.Exists(path) && TryRead(path) is { } read && albums.TrueForAll(album => album.Cover.Hash != read.Hash))
            {
                albums.Add((key, read));
            }

            if (albums.Count == count)
            {
                break;
            }
        }

        return albums;
    }

    // One broken cover must not cost the playlist all the others.
    private Cover? TryRead(string path)
    {
        try
        {
            var image = File.ReadAllBytes(path);
            using var stream = new MemoryStream(image, writable: false);
            BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return new Cover(image, Convert.ToHexString(SHA256.HashData(image)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || ImageDecoding.IsDecodeFailure(ex))
        {
            LogCoverSkipped(path, ex.Message);
            return null;
        }
    }

    private static string HashOf(IEnumerable<Cover> covers) =>
        Convert.ToHexString(SHA256.HashData(covers.SelectMany(cover => Convert.FromHexString(cover.Hash)).Prepend(DrawingVersion).ToArray()))
            .ToLowerInvariant()[..HashHexLength];

    private static BitmapSource Draw(IReadOnlyList<byte[]> images)
    {
        var spiral = FibonacciSpiral.Create(images.Count);

        // The largest tile is about as large as a thumbnail, so nothing is blown up.
        var unit = JpegThumbnailStore.ThumbnailWidth / spiral.Height;
        var side = spiral.Height * unit;
        var stride = side * BytesPerPixel;
        var canvas = new byte[stride * side];
        for (var i = 0; i < images.Count; i++)
        {
            var (x, y, width, height) = spiral.Tiles[i];
            var place = new Int32Rect(x * unit, y * unit, width * unit, height * unit);
            CopyMiddle(images[i], place, canvas, stride);
        }

        return BitmapSource.Create(side, side, Dpi, Dpi, Pixels, null, canvas, stride);
    }

    // Fills the place with the middle of the picture, cutting off what does not fit.
    private static void CopyMiddle(byte[] image, Int32Rect place, byte[] canvas, int stride)
    {
        var picture = new FormatConvertedBitmap(DecodeToFill(image, place.Width, place.Height), Pixels, null, 0);
        var middle = new Int32Rect(
            (picture.PixelWidth - place.Width) / 2, (picture.PixelHeight - place.Height) / 2, place.Width, place.Height);
        picture.CopyPixels(middle, canvas, stride, (place.Y * stride) + (place.X * BytesPerPixel));
    }

    // Decodes to the smallest size that covers the wanted one, the right way up.
    private static BitmapSource DecodeToFill(byte[] bytes, int width, int height)
    {
        using var probe = new MemoryStream(bytes, writable: false);
        var original = BitmapFrame.Create(probe, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var orientation = PictureOrientation.Read(original);
        if (PictureOrientation.IsOnItsSide(orientation))
        {
            (width, height) = (height, width);
        }

        var isWider = (long)original.PixelWidth * height > (long)original.PixelHeight * width;

        using var stream = new MemoryStream(bytes, writable: false);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (isWider)
        {
            image.DecodePixelHeight = height;
        }
        else
        {
            image.DecodePixelWidth = width;
        }

        image.StreamSource = stream;
        image.EndInit();
        return PictureOrientation.Turn(image, orientation);
    }

    private static void WriteAtomically(string path, BitmapSource picture)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";
        using (var file = File.Create(temporaryPath))
        {
            var encoder = new JpegBitmapEncoder { QualityLevel = JpegQuality };
            encoder.Frames.Add(BitmapFrame.Create(picture));
            encoder.Save(file);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    // An old picture can still be open for reading. It then goes the next time; the new one is fine without that.
    private void DeleteAllExcept(long playlistId, string? keep)
    {
        if (!Directory.Exists(_root))
        {
            return;
        }

        try
        {
            foreach (var path in Directory.EnumerateFiles(_root, FilePrefix(playlistId) + "*")
                .Where(path => !string.Equals(path, keep, StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogDeleteFailed(playlistId, ex.Message);
        }
    }

    private static string FilePrefix(long playlistId) => playlistId.ToString(CultureInfo.InvariantCulture) + "-";

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not draw the cover of playlist {PlaylistId}: {Reason}")]
    private partial void LogDrawFailed(long playlistId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete an old cover of playlist {PlaylistId}: {Reason}")]
    private partial void LogDeleteFailed(long playlistId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Left {Path} out of a playlist cover: {Reason}")]
    private partial void LogCoverSkipped(string path, string reason);

    private sealed record Cover(byte[] Image, string Hash);
}
