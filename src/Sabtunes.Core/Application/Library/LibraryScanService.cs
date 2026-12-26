using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Brings the library database in line with the files on disk, reading tags only for new or changed files.
/// </summary>
public sealed partial class LibraryScanService
{
    private const int WriteBatchSize = 1000;

    // Tag reading is mostly disk-bound; more readers than this thrash spinning disks.
    private const int TagReadParallelism = 4;

    private readonly IAudioFileSource _fileSource;
    private readonly ITagReader _tagReader;
    private readonly ILibraryRepository _repository;
    private readonly ISoundGraphStore _soundGraphs;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LibraryScanService> _logger;

    /// <summary>Initializes a new instance of the <see cref="LibraryScanService"/> class.</summary>
    /// <param name="fileSource">Finds audio files.</param>
    /// <param name="tagReader">Reads tags.</param>
    /// <param name="repository">Stores tracks and albums.</param>
    /// <param name="soundGraphs">Forgets the songs that are gone.</param>
    /// <param name="timeProvider">Supplies the current time.</param>
    /// <param name="logger">The logger.</param>
    public LibraryScanService(
        IAudioFileSource fileSource,
        ITagReader tagReader,
        ILibraryRepository repository,
        ISoundGraphStore soundGraphs,
        TimeProvider timeProvider,
        ILogger<LibraryScanService> logger)
    {
        _fileSource = fileSource;
        _tagReader = tagReader;
        _repository = repository;
        _soundGraphs = soundGraphs;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Scans the library folders and updates tracks and albums.
    /// </summary>
    /// <remarks>
    /// Does blocking database work: call from a background thread.
    /// Tracks under folders that are currently unavailable are kept, so unplugging a drive does not empty the library.
    /// </remarks>
    /// <param name="roots">The library folders.</param>
    /// <param name="progress">Receives tag-reading progress; may be <see langword="null"/>.</param>
    /// <param name="cancellationToken">Stops the scan; work already written stays.</param>
    /// <returns>The scan outcome.</returns>
    public async Task<ScanResult> ScanAsync(
        IReadOnlyList<string> roots,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var stopwatch = Stopwatch.StartNew();
        var normalizedRoots = roots.Select(NormalizeRoot).ToList();
        LogScanStarted(normalizedRoots.Count);

        var plan = BuildPlan(normalizedRoots, cancellationToken);
        return await ApplyPlanAsync(plan, progress, stopwatch, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the tags of albums again, even when their files look unchanged, and has their covers looked for again.
    /// </summary>
    /// <remarks>
    /// Does blocking database work: call from a background thread. New files beside the albums' tracks are added
    /// and missing ones removed, as in a full scan. Albums with tracks on an unavailable drive are left as they are.
    /// </remarks>
    /// <param name="albumIds">The albums.</param>
    /// <param name="roots">The library folders, to tell an unplugged drive from deleted files.</param>
    /// <param name="progress">Receives tag-reading progress; may be <see langword="null"/>.</param>
    /// <param name="cancellationToken">Stops the scan; work already written stays.</param>
    /// <returns>The scan outcome.</returns>
    public async Task<ScanResult> RescanAlbumsAsync(
        IReadOnlyCollection<long> albumIds,
        IReadOnlyList<string> roots,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(albumIds);
        ArgumentNullException.ThrowIfNull(roots);

        var stopwatch = Stopwatch.StartNew();
        LogAlbumRescanStarted(albumIds.Count);

        var normalizedRoots = roots.Select(NormalizeRoot).ToList();
        var availableRoots = normalizedRoots.Where(_fileSource.IsAvailable).ToList();
        var pathsByAlbum = albumIds.Distinct().ToDictionary(
            id => id,
            id => _repository.GetAlbumTracks(id).Select(track => track.Path).ToList());

        // Albums on an unplugged drive are left out: the artwork pass would find no cover and delete the thumbnail.
        var reachable = pathsByAlbum
            .Where(album => !album.Value.Any(path => IsUnderUnavailableRoot(path, normalizedRoots, availableRoots)))
            .ToDictionary();

        // First, so covers are still looked for by the next artwork pass if the rescan is cancelled.
        _repository.ResetArtworkChecked(reachable.Keys);
        var plan = BuildAlbumsPlan(reachable.Values.SelectMany(paths => paths), cancellationToken);
        return await ApplyPlanAsync(plan, progress, stopwatch, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ScanResult> ApplyPlanAsync(
        ScanPlan plan,
        IProgress<ScanProgress>? progress,
        Stopwatch stopwatch,
        CancellationToken cancellationToken)
    {
        _repository.RemoveTracks(plan.RemovedPaths);
        _soundGraphs.Delete(plan.RemovedPaths);

        int updated, failed;
        try
        {
            (updated, failed) = await ReadAndStoreAsync(plan.ChangedFiles, progress, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Removals and finished batches are already stored; keep the albums table in step with them.
            RebuildAlbums();
            throw;
        }

        RebuildAlbums();

        var result = new ScanResult(plan.FilesFound, updated, plan.RemovedPaths.Count, failed, stopwatch.Elapsed);
        LogScanCompleted(result.FilesFound, result.TracksUpdated, result.TracksRemoved, result.FilesFailed, (long)result.Elapsed.TotalMilliseconds);
        return result;
    }

    private void RebuildAlbums() => _repository.RebuildAlbums(_timeProvider.GetUtcNow().UtcDateTime);

    // Drive roots keep their separator ("E:\"); every other root loses it ("E:\Music").
    private static string NormalizeRoot(string root) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    private ScanPlan BuildPlan(IReadOnlyList<string> roots, CancellationToken cancellationToken)
    {
        var known = _repository.GetFileStamps();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changed = new List<AudioFileInfo>();
        var availableRoots = new List<string>();

        foreach (var root in roots)
        {
            if (!_fileSource.IsAvailable(root))
            {
                LogRootUnavailable(root);
                continue;
            }

            availableRoots.Add(root);
            foreach (var file in _fileSource.EnumerateAudioFiles(root, cancellationToken))
            {
                // Overlapping roots (a folder and its parent) list the same file twice.
                if (!seen.Add(file.Path))
                {
                    continue;
                }

                if (!known.TryGetValue(file.Path, out var stamp) || stamp != file.Stamp)
                {
                    changed.Add(file);
                }
            }
        }

        var removed = known.Keys
            .Where(path => !seen.Contains(path) && !IsUnderUnavailableRoot(path, roots, availableRoots))
            .ToList();

        return new ScanPlan(seen.Count, changed, removed);
    }

    // Looks only at the folders the albums' tracks are in, not below them: a track lying loose in the music
    // folder must not turn this into a full scan.
    private ScanPlan BuildAlbumsPlan(IEnumerable<string> trackPaths, CancellationToken cancellationToken)
    {
        var albumPaths = trackPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var folders = albumPaths
            .Select(Path.GetDirectoryName)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(_fileSource.IsAvailable);

        var known = _repository.GetFileStamps();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var toRead = new List<AudioFileInfo>();
        foreach (var file in folders.SelectMany(folder => _fileSource.EnumerateFolder(folder, cancellationToken)))
        {
            seen.Add(file.Path);
            var isUnchanged = known.TryGetValue(file.Path, out var stamp) && stamp == file.Stamp;
            if (albumPaths.Contains(file.Path) || !isUnchanged)
            {
                toRead.Add(file);
            }
        }

        return new ScanPlan(seen.Count, toRead, albumPaths.Where(path => !seen.Contains(path)).ToList());
    }

    private static bool IsUnderUnavailableRoot(string path, IReadOnlyList<string> roots, List<string> availableRoots) =>
        roots.Any(root => !availableRoots.Contains(root) && IsUnder(path, root));

    internal static bool IsUnder(string path, string root)
    {
        if (path.Length <= root.Length || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Path.EndsInDirectorySeparator(root) || path[root.Length] == Path.DirectorySeparatorChar;
    }

    private async Task<(int Updated, int Failed)> ReadAndStoreAsync(
        IReadOnlyList<AudioFileInfo> files,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (files.Count == 0)
        {
            return (0, 0);
        }

        var channel = Channel.CreateBounded<Track>(new BoundedChannelOptions(WriteBatchSize * 2)
        {
            SingleReader = true,
        });
        var failed = new StrongBox<int>();

        var consumer = StoreTracksAsync(channel, files.Count, progress, cancellationToken);
        var producer = ReadTracksAsync(files, channel.Writer, failed, cancellationToken);

        // Consumer first, so a database failure surfaces instead of the producer's "channel closed".
        await Task.WhenAll(consumer, producer).ConfigureAwait(false);
        return (await consumer.ConfigureAwait(false), failed.Value);
    }

    private async Task ReadTracksAsync(
        IReadOnlyList<AudioFileInfo> files,
        ChannelWriter<Track> writer,
        StrongBox<int> failed,
        CancellationToken cancellationToken)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = TagReadParallelism,
            CancellationToken = cancellationToken,
        };

        try
        {
            await Parallel.ForEachAsync(files, options, async (file, token) =>
            {
                if (TryReadTrack(file, out var track))
                {
                    await writer.WriteAsync(track, token).ConfigureAwait(false);
                }
                else
                {
                    Interlocked.Increment(ref failed.Value);
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task<int> StoreTracksAsync(
        Channel<Track> channel,
        int total,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        var batch = new List<Track>(WriteBatchSize);
        var stored = 0;

        try
        {
            await foreach (var track in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                batch.Add(track);
                if (batch.Count == WriteBatchSize)
                {
                    Flush();
                }
            }

            Flush();
            return stored;
        }
        catch
        {
            // Unblock readers waiting on a full channel; they will stop with ChannelClosedException.
            channel.Writer.TryComplete();
            throw;
        }

        void Flush()
        {
            if (batch.Count == 0)
            {
                return;
            }

            _repository.UpsertTracks(batch);
            stored += batch.Count;
            batch.Clear();
            progress?.Report(new ScanProgress(stored, total));
        }
    }

    private bool TryReadTrack(AudioFileInfo file, [NotNullWhen(true)] out Track? track)
    {
        try
        {
            track = TrackFactory.Create(file, _tagReader.Read(file.Path));
            return true;
        }
        catch (TagReadException ex)
        {
            LogFileSkipped(file.Path, ex.Message);
            track = null;
            return false;
        }
        catch (Exception ex)
        {
            // Per-file boundary: tag libraries throw arbitrary exceptions on damaged tags,
            // and one bad file must not abort the scan.
            LogFileFailedUnexpectedly(file.Path, ex);
            track = null;
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Library scan started for {RootCount} folder(s)")]
    private partial void LogScanStarted(int rootCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rescan started for {AlbumCount} album(s)")]
    private partial void LogAlbumRescanStarted(int albumCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Library scan finished: {FilesFound} files, {Updated} updated, {Removed} removed, {Failed} failed in {ElapsedMs} ms")]
    private partial void LogScanCompleted(int filesFound, int updated, int removed, int failed, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Library folder unavailable, keeping its tracks: {Root}")]
    private partial void LogRootUnavailable(string root);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped unreadable file {Path}: {Reason}")]
    private partial void LogFileSkipped(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped file {Path} after an unexpected error")]
    private partial void LogFileFailedUnexpectedly(string path, Exception exception);

    private sealed record ScanPlan(int FilesFound, IReadOnlyList<AudioFileInfo> ChangedFiles, IReadOnlyList<string> RemovedPaths);
}
