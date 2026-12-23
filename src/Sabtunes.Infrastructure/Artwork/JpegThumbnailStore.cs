using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Stores 200 px JPEG thumbnails at <c>thumbs\&lt;xx&gt;\&lt;hash&gt;.jpg</c>, sharded by the first two hash
/// characters so no folder holds more than a few hundred files.
/// </summary>
internal sealed partial class JpegThumbnailStore : IThumbnailStore
{
    internal const int ThumbnailWidth = 200;
    private const int JpegQuality = 85;
    private const int ShardLength = 2;

    // 160 bits of SHA-256 is far beyond collision range for a music library and keeps names short.
    private const int HashHexLength = 40;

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

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(albumKey)))
            .ToLowerInvariant()[..HashHexLength];
        return Path.Join(_root, hash[..ShardLength], hash + ".jpg");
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
            WriteAtomically(path, thumbnail);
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

    private static void WriteAtomically(string path, BitmapSource thumbnail)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";

        using (var file = File.Create(temporaryPath))
        {
            var encoder = new JpegBitmapEncoder { QualityLevel = JpegQuality };
            encoder.Frames.Add(BitmapFrame.Create(thumbnail));
            encoder.Save(file);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cover image for album {AlbumKey} could not be decoded: {Reason}")]
    private partial void LogImageUndecodable(string albumKey, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write thumbnail {Path}: {Reason}")]
    private partial void LogWriteFailed(string path, string reason);
}
