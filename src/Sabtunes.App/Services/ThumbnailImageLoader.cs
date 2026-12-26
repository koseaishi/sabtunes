using System.Diagnostics.CodeAnalysis;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.App.Services;

/// <summary>
/// Loads album thumbnails off the UI thread and keeps recently shown ones in memory.
/// </summary>
/// <remarks>Call from the UI thread only; the cache is not synchronized.</remarks>
public sealed partial class ThumbnailImageLoader : IRecipient<ArtworkUpdatedMessage>
{
    // About 48 MB of decoded 200 px thumbnails: a few screens of tiles plus scroll-back.
    private const int CacheCapacity = 300;

    private readonly LruCache<string, ImageSource> _cache = new(CacheCapacity);
    private readonly IMessenger _messenger;
    private readonly ILogger<ThumbnailImageLoader> _logger;

    // Bumped when thumbnails change on disk, so loads started before then don't refill the cache with old images.
    private int _cacheGeneration;

    public ThumbnailImageLoader(IMessenger messenger, ILogger<ThumbnailImageLoader> logger)
    {
        ArgumentNullException.ThrowIfNull(messenger);

        _messenger = messenger;
        _logger = logger;
        messenger.Register<ArtworkUpdatedMessage>(this);
    }

    public bool TryGetCached(string path, [NotNullWhen(true)] out ImageSource? image) =>
        _cache.TryGet(path, out image);

    /// <summary>
    /// Loads a thumbnail. Returns <see langword="null"/> when the file does not exist (album without
    /// artwork), cannot be read, or the load was cancelled before it started.
    /// </summary>
    public async Task<ImageSource?> LoadAsync(string path, CancellationToken cancellationToken)
    {
        var generation = _cacheGeneration;
        var image = await Task.Run(() => Decode(path, cancellationToken), CancellationToken.None);
        if (image is not null && generation == _cacheGeneration)
        {
            _cache.Add(path, image);
        }

        return image;
    }

    public void Receive(ArtworkUpdatedMessage message)
    {
        _cacheGeneration++;
        _cache.Clear();
        _messenger.Send(new ThumbnailsReplacedMessage());
    }

    /// <summary>Logs a failure the loader did not expect while showing a thumbnail.</summary>
    public void ReportUnexpectedFailure(string path, Exception exception) =>
        LogUnexpectedFailure(path, exception);

    private BitmapImage? Decode(string path, CancellationToken cancellationToken)
    {
        // Tiles scrolled out of view cancel their load; skip the disk read entirely.
        if (cancellationToken.IsCancellationRequested || !File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(File.ReadAllBytes(path), writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();

            // Frozen bitmaps can be handed from this worker thread to the UI thread.
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || ImageDecoding.IsDecodeFailure(ex))
        {
            LogThumbnailUnreadable(path, ex.Message);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not load thumbnail {Path}: {Reason}")]
    private partial void LogThumbnailUnreadable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error showing thumbnail {Path}")]
    private partial void LogUnexpectedFailure(string path, Exception exception);
}
