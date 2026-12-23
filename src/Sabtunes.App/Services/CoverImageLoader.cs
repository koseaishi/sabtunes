using System.Diagnostics.CodeAnalysis;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.App.Services;

/// <summary>
/// Loads a track's full-size album cover (for the now-playing panel) off the UI thread.
/// </summary>
/// <remarks>
/// The last few covers are kept, so going back to an album shows its cover at once. The cache is used on the UI
/// thread only: lookups happen there and loads add to it after they resume there.
/// </remarks>
public sealed partial class CoverImageLoader : IRecipient<CoverChosenMessage>
{
    // Sharp at the panel's widest on a 2x display, without holding a 3000 px scan in memory.
    private const int DecodePixelWidth = 800;

    // About 2.5 MB each at 800 px; enough for clicking back and forth between nearby albums.
    private const int CacheCapacity = 16;

    private readonly LruCache<string, ImageSource> _cache = new(CacheCapacity);
    private int _cacheGeneration;

    private readonly IArtworkReader _artworkReader;
    private readonly ILogger<CoverImageLoader> _logger;

    public CoverImageLoader(IArtworkReader artworkReader, IMessenger messenger, ILogger<CoverImageLoader> logger)
    {
        _artworkReader = artworkReader;
        _logger = logger;
        messenger.Register(this);
    }

    /// <summary>Raised when covers may have changed, so the images showing them load again.</summary>
    public event EventHandler? CoversChanged;

    /// <inheritdoc />
    public void Receive(CoverChosenMessage message)
    {
        _cacheGeneration++;
        _cache.Clear();
        CoversChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Loads the cover, or <see langword="null"/> when the album has none or it cannot be decoded.</summary>
    public async Task<ImageSource?> LoadAsync(string trackPath)
    {
        var generation = _cacheGeneration;
        var image = await Task.Run(() => Decode(trackPath));

        // A cover chosen while this one loaded makes it stale; show it, but do not keep it.
        if (image is not null && generation == _cacheGeneration)
        {
            _cache.Add(trackPath, image);
        }

        return image;
    }

    /// <summary>Gets a cover loaded before, without waiting.</summary>
    public bool TryGetCached(string trackPath, [NotNullWhen(true)] out ImageSource? image) =>
        _cache.TryGet(trackPath, out image);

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
