using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Keeps album thumbnails in step with the library, so the album grid never opens audio files.
/// </summary>
public sealed partial class ArtworkService
{
    // Albums are marked done per chunk, so a cancelled pass keeps its progress.
    private const int ChunkSize = 200;

    // Decoding and resizing covers is CPU-bound; leave cores free for the UI.
    private const int MaxParallelism = 4;

    private readonly ILibraryRepository _repository;
    private readonly IArtworkReader _artworkReader;
    private readonly IThumbnailStore _thumbnailStore;
    private readonly IAudioFileSource _fileSource;
    private readonly ILogger<ArtworkService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ArtworkService"/> class.</summary>
    /// <param name="repository">Stores albums.</param>
    /// <param name="artworkReader">Reads cover images.</param>
    /// <param name="thumbnailStore">Stores thumbnails.</param>
    /// <param name="fileSource">Tells whether an album's folder can be reached.</param>
    /// <param name="logger">The logger.</param>
    public ArtworkService(
        ILibraryRepository repository,
        IArtworkReader artworkReader,
        IThumbnailStore thumbnailStore,
        IAudioFileSource fileSource,
        ILogger<ArtworkService> logger)
    {
        _repository = repository;
        _artworkReader = artworkReader;
        _thumbnailStore = thumbnailStore;
        _fileSource = fileSource;
        _logger = logger;
    }

    /// <summary>
    /// Creates, replaces or deletes thumbnails for albums that changed since the last pass.
    /// </summary>
    /// <remarks>Blocking and CPU-heavy: call from a background thread.</remarks>
    /// <param name="progress">Receives albums processed so far; may be <see langword="null"/>.</param>
    /// <param name="cancellationToken">Stops the pass; finished chunks stay marked as done.</param>
    /// <returns>The number of thumbnails written or deleted, i.e. how many images on disk changed.</returns>
    /// <remarks>
    /// Albums without a cover are left unchecked, so a cover image added to the folder later is picked up
    /// by the next pass. Failed writes are also left unchecked so they are retried.
    /// </remarks>
    public int UpdateThumbnails(IProgress<ScanProgress>? progress, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var albums = _repository.GetAlbumsNeedingArtwork();
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = MaxParallelism,
            CancellationToken = cancellationToken,
        };

        var processed = 0;
        var changed = 0;
        foreach (var chunk in albums.Chunk(ChunkSize))
        {
            var done = new ConcurrentBag<AlbumArtworkSource>();
            Parallel.ForEach(chunk, options, album =>
            {
                var outcome = UpdateThumbnail(album);
                if (outcome.IsSettled)
                {
                    done.Add(album);
                }

                if (outcome.ImageChanged)
                {
                    Interlocked.Increment(ref changed);
                }
            });

            _repository.MarkArtworkChecked(done);
            processed += chunk.Length;
            progress?.Report(new ScanProgress(processed, albums.Count));
        }

        if (albums.Count > 0)
        {
            LogPassCompleted(albums.Count, changed, stopwatch.ElapsedMilliseconds);
        }

        return changed;
    }

    private ArtworkOutcome UpdateThumbnail(AlbumArtworkSource album)
    {
        try
        {
            var cover = _artworkReader.ReadCover(album.CoverTrackPath);
            if (cover is null)
            {
                // On an unplugged drive the cover is only out of reach: its thumbnail stays until the drive is back.
                if (Path.GetDirectoryName(album.CoverTrackPath) is { } folder && !_fileSource.IsAvailable(folder))
                {
                    return new ArtworkOutcome(IsSettled: false, ImageChanged: false);
                }

                return new ArtworkOutcome(IsSettled: false, ImageChanged: _thumbnailStore.Delete(album.AlbumKey));
            }

            return _thumbnailStore.Save(album.AlbumKey, cover) switch
            {
                ThumbnailSaveResult.Saved => new ArtworkOutcome(IsSettled: true, ImageChanged: true),
                ThumbnailSaveResult.ImageUndecodable => new ArtworkOutcome(IsSettled: true, ImageChanged: false),
                _ => new ArtworkOutcome(IsSettled: false, ImageChanged: false),
            };
        }
        catch (Exception ex)
        {
            // Per-album boundary: tag libraries throw arbitrary exceptions on damaged files. Settle the album
            // so one broken file does not fail every pass.
            LogAlbumFailedUnexpectedly(album.CoverTrackPath, ex);
            return new ArtworkOutcome(IsSettled: true, ImageChanged: false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Artwork pass finished: {AlbumCount} album(s) checked, {ChangedCount} thumbnail(s) changed in {ElapsedMs} ms")]
    private partial void LogPassCompleted(int albumCount, int changedCount, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Artwork skipped for album of {TrackPath} after an unexpected error")]
    private partial void LogAlbumFailedUnexpectedly(string trackPath, Exception exception);

    /// <param name="IsSettled">Whether the album can be marked checked until its tracks change.</param>
    /// <param name="ImageChanged">Whether a thumbnail file was written or deleted.</param>
    private readonly record struct ArtworkOutcome(bool IsSettled, bool ImageChanged);
}
