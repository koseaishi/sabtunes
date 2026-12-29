using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Plays files that were opened from outside the app, whether or not they are in the library. They go into the queue
/// after the current song and start at once, so opening one loses nothing that was queued.
/// </summary>
/// <remarks>Belongs to the UI thread, like <see cref="PlaybackService"/>.</remarks>
public sealed partial class OpenedFileService
{
    // Windows hands several selected files over one by one.
    private static readonly TimeSpan SameSelectionTime = TimeSpan.FromSeconds(2);

    private readonly ILibraryRepository _repository;
    private readonly IAudioFileSource _files;
    private readonly ITagReader _tags;
    private readonly PlaybackService _playback;
    private readonly TimeProvider _time;
    private readonly ILogger<OpenedFileService> _logger;

    private Track? _last;
    private long _lastOpenedAt;

    /// <summary>Initializes a new instance of the <see cref="OpenedFileService"/> class.</summary>
    /// <param name="repository">Knows the songs of the library.</param>
    /// <param name="files">Finds the other files.</param>
    /// <param name="tags">Reads their tags.</param>
    /// <param name="playback">Plays them.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The logger.</param>
    public OpenedFileService(
        ILibraryRepository repository,
        IAudioFileSource files,
        ITagReader tags,
        PlaybackService playback,
        TimeProvider time,
        ILogger<OpenedFileService> logger)
    {
        _repository = repository;
        _files = files;
        _tags = tags;
        _playback = playback;
        _time = time;
        _logger = logger;
    }

    /// <summary>Plays files now, or after the ones opened a moment ago. Call it again only once it is done.</summary>
    /// <param name="paths">The full paths. What is not an audio file is skipped.</param>
    /// <returns>A task that completes once the first one plays.</returns>
    public async Task OpenAsync(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var tracks = await Task.Run(() => paths.Select(Find).OfType<Track>().ToList()).ConfigureAwait(true);
        if (tracks.Count == 0)
        {
            return;
        }

        var previous = _last is not null && _time.GetElapsedTime(_lastOpenedAt) < SameSelectionTime ? IndexOf(_last) : -1;
        _last = tracks[^1];
        _lastOpenedAt = _time.GetTimestamp();
        if (previous >= 0)
        {
            await _playback.InsertAsync(tracks, previous + 1).ConfigureAwait(true);
            return;
        }

        await _playback.PlayNextAsync(tracks).ConfigureAwait(true);
        if (!ReferenceEquals(_playback.CurrentTrack, tracks[0]) && IndexOf(tracks[0]) is >= 0 and var index)
        {
            await _playback.PlayItemAsync(_playback.Queue[index]).ConfigureAwait(true);
        }

        // Opening the device can take longer than the files of one selection are apart.
        _lastOpenedAt = _time.GetTimestamp();
    }

    // By reference: the same song may be in the queue already.
    private int IndexOf(Track track)
    {
        for (var i = 0; i < _playback.Queue.Count; i++)
        {
            if (ReferenceEquals(_playback.Queue[i].Track, track))
            {
                return i;
            }
        }

        return -1;
    }

    private Track? Find(string path)
    {
        if (_repository.GetTracksByPath([path]) is [var known, ..])
        {
            return known;
        }

        try
        {
            var file = Path.GetDirectoryName(path) is { } folder
                ? _files.EnumerateFolder(folder, CancellationToken.None)
                    .FirstOrDefault(found => string.Equals(found.Path, path, StringComparison.OrdinalIgnoreCase))
                : null;
            if (file is not null)
            {
                return TrackFactory.Create(file, _tags.Read(path));
            }

            LogSkipped(path, "not an audio file");
        }
        catch (Exception ex) when (ex is TagReadException or IOException or UnauthorizedAccessException)
        {
            LogSkipped(path, ex.Message);
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not open {Path}: {Reason}")]
    private partial void LogSkipped(string path, string reason);
}
