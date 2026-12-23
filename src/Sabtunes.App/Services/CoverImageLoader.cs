using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.App.Services;

/// <summary>
/// Loads a track's full-size album cover (for the now-playing panel) off the UI thread.
/// </summary>
/// <remarks>Uncached: only one large cover is on screen at a time and it changes once per track.</remarks>
public sealed partial class CoverImageLoader
{
    // Sharp at the panel's widest on a 2x display, without holding a 3000 px scan in memory.
    private const int DecodePixelWidth = 800;

    private readonly IArtworkReader _artworkReader;
    private readonly ILogger<CoverImageLoader> _logger;

    public CoverImageLoader(IArtworkReader artworkReader, ILogger<CoverImageLoader> logger)
    {
        _artworkReader = artworkReader;
        _logger = logger;
    }

    /// <summary>Loads the cover, or <see langword="null"/> when the album has none or it cannot be decoded.</summary>
    public async Task<ImageSource?> LoadAsync(string trackPath) => await Task.Run(() => Decode(trackPath));

    /// <summary>Logs a failure the loader did not expect while showing a cover.</summary>
    public void ReportUnexpectedFailure(string trackPath, Exception exception) =>
        LogUnexpectedFailure(trackPath, exception);

    private BitmapImage? Decode(string trackPath)
    {
        var bytes = _artworkReader.ReadCover(trackPath);
        if (bytes is null)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = DecodePixelWidth;
            image.StreamSource = stream;
            image.EndInit();

            // Frozen bitmaps can be handed from this worker thread to the UI thread.
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ImageDecoding.IsDecodeFailure(ex))
        {
            LogCoverUndecodable(trackPath, ex.Message);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not decode the cover of {Path}: {Reason}")]
    private partial void LogCoverUndecodable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error showing the cover of {Path}")]
    private partial void LogUnexpectedFailure(string path, Exception exception);
}
