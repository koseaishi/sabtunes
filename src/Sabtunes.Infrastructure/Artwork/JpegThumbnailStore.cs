using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Stores 200 px JPEG thumbnails at <c>thumbs\&lt;xx&gt;\&lt;hash&gt;.jpg</c>, sharded by the first two hash
/// characters so no folder holds more than a few hundred files. See-through covers are PNGs inside; see <see cref="CoverFile"/>.
/// </summary>
internal sealed partial class JpegThumbnailStore : IThumbnailStore
{
    internal const int ThumbnailWidth = 200;
    private const int JpegQuality = 85;

    private readonly string _root;
    private readonly ILogger<JpegThumbnailStore> _logger;

    public JpegThumbnailStore(StoragePaths paths, ILogger<JpegThumbnailStore> logger)
    {
        _root = paths.ThumbnailRoot;
        _logger = logger;
    }

    public string GetThumbnailPath(string albumKey)
    {
        ArgumentNullException.ThrowIfNull(albumKey);

        return HashedPaths.Find(_root, albumKey, ".jpg");
    }

    public ThumbnailSaveResult Save(string albumKey, byte[] imageBytes)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);

        var path = GetThumbnailPath(albumKey);
        BitmapImage thumbnail;
        try
        {
            thumbnail = DecodeResized(imageBytes);
        }
        catch (Exception ex) when (ImageDecoding.IsDecodeFailure(ex))
        {
            LogImageUndecodable(albumKey, ex.Message);
            return ThumbnailSaveResult.ImageUndecodable;
        }

        try
        {
            CoverFile.Write(path, thumbnail, JpegQuality);
            return ThumbnailSaveResult.Saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogWriteFailed(path, ex.Message);
            return ThumbnailSaveResult.WriteFailed;
        }
    }

    public bool Delete(string albumKey)
    {
        var path = GetThumbnailPath(albumKey);
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogWriteFailed(path, ex.Message);
            return false;
        }
    }

    private static BitmapImage DecodeResized(byte[] imageBytes)
    {
        using var stream = new MemoryStream(imageBytes, writable: false);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;

        // Width only, so WIC keeps the aspect ratio while decoding straight to the small size.
        image.DecodePixelWidth = ThumbnailWidth;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cover image for album {AlbumKey} could not be decoded: {Reason}")]
    private partial void LogImageUndecodable(string albumKey, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write thumbnail {Path}: {Reason}")]
    private partial void LogWriteFailed(string path, string reason);
}
