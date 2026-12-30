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
public sealed partial class CoverImageLoader : IRecipient<CoverChosenMessage>, IRecipient<ArtworkUpdatedMessage>,
    IRecipient<TagsChangedMessage>
{
    // Sharp on the page with the playing song in a large window, without holding a 3000 px scan in memory.
    private const int LargestPixelWidth = 1200;

    // At most about 6 MB each; enough for clicking back and forth between nearby albums.
    private const int CacheCapacity = 8;

    private readonly LruCache<string, ImageSource> _cache = new(CacheCapacity);
    private int _cacheGeneration;

    // Loads under way: the panel and the player bar show the same cover and ask for it at the same moment.
    private readonly Dictionary<string, Task<ImageSource?>> _loading = new(StringComparer.Ordinal);

    private readonly IArtworkReader _artworkReader;
    private readonly ILogger<CoverImageLoader> _logger;

    public CoverImageLoader(IArtworkReader artworkReader, IMessenger messenger, ILogger<CoverImageLoader> logger)
    {
        _artworkReader = artworkReader;
        _logger = logger;
        messenger.RegisterAll(this);
    }

    /// <summary>Raised when covers may have changed, so the images showing them load again.</summary>
    public event EventHandler? CoversChanged;

    /// <inheritdoc />
    public void Receive(CoverChosenMessage message) => ForgetCovers();

    /// <inheritdoc />
    public void Receive(ArtworkUpdatedMessage message) => ForgetCovers();

    /// <inheritdoc />
    public void Receive(TagsChangedMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.HasNewCover)
        {
            ForgetCovers();
        }
    }

    /// <summary>Loads the cover, or <see langword="null"/> when the album has none or it cannot be decoded.</summary>
    public Task<ImageSource?> LoadAsync(string trackPath)
    {
        if (_loading.TryGetValue(trackPath, out var underWay))
        {
            return underWay;
        }

        var load = LoadNewAsync(trackPath);
        if (!load.IsCompleted)
        {
            _loading[trackPath] = load;
        }

        return load;
    }

    /// <summary>Gets a cover loaded before, without waiting.</summary>
    public bool TryGetCached(string trackPath, [NotNullWhen(true)] out ImageSource? image) =>
        _cache.TryGet(trackPath, out image);

    /// <summary>Logs a failure the loader did not expect while showing a cover.</summary>
    public void ReportUnexpectedFailure(string trackPath, Exception exception) =>
        LogUnexpectedFailure(trackPath, exception);

    private async Task<ImageSource?> LoadNewAsync(string trackPath)
    {
        var generation = _cacheGeneration;
        ImageSource? image = null;
        try
        {
            image = await Task.Run(() => Decode(trackPath));
        }
        finally
        {
            // A cover chosen while this one loaded makes it stale; show it, but do not keep it.
            if (generation == _cacheGeneration)
            {
                _loading.Remove(trackPath);
                if (image is not null)
                {
                    _cache.Add(trackPath, image);
                }
            }
        }

        return image;
    }

    private void ForgetCovers()
    {
        _cacheGeneration++;
        _cache.Clear();
        _loading.Clear();
        CoversChanged?.Invoke(this, EventArgs.Empty);
    }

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
            if (WidthOf(stream) > LargestPixelWidth)
            {
                image.DecodePixelWidth = LargestPixelWidth;
            }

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

    // Reads only the header. A smaller cover is left as it is: enlarging it takes memory and shows nothing more.
    private static int WidthOf(MemoryStream stream)
    {
        var width = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;
        stream.Position = 0;
        return width;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not decode the cover of {Path}: {Reason}")]
    private partial void LogCoverUndecodable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error showing the cover of {Path}")]
    private partial void LogUnexpectedFailure(string path, Exception exception);
}
