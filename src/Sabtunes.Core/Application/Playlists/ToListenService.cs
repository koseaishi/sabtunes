using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// The albums saved to listen to later. An album counts as played once each song it had when it was saved was
/// played, and stays until it is removed.
/// </summary>
/// <remarks>
/// Their songs are what is stored, so an album stays saved when its title or artist changes. Use it from the UI thread: its
/// event is raised there.
/// </remarks>
public sealed partial class ToListenService : IDisposable
{
    private readonly IToListenRepository _songs;
    private readonly ILibraryRepository _library;
    private readonly PlaybackService _playback;
    private readonly ILogger<ToListenService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ToListenService"/> class.</summary>
    /// <param name="songs">Stores the songs.</param>
    /// <param name="library">Knows which songs an album has.</param>
    /// <param name="playback">Reports the songs that were played.</param>
    /// <param name="logger">The logger.</param>
    public ToListenService(
        IToListenRepository songs, ILibraryRepository library, PlaybackService playback, ILogger<ToListenService> logger)
    {
        _songs = songs;
        _library = library;
        _playback = playback;
        _logger = logger;
        _playback.TrackFinished += OnTrackFinished;
    }

    /// <summary>Raised when albums were saved, removed or played.</summary>
    public event EventHandler? Changed;

    /// <summary>Saves the whole albums some songs are on. Albums saved before count as not played again.</summary>
    /// <param name="tracks">One or more songs of each album.</param>
    /// <returns>A task that completes once they are stored.</returns>
    public Task SaveAlbumsAsync(IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        return ChangeAsync(() => _songs.Save(FindAlbumPaths(tracks)));
    }

    /// <summary>Takes the whole albums some songs are on off again.</summary>
    /// <param name="tracks">One or more songs of each album.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public Task RemoveAlbumsAsync(IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        return ChangeAsync(() => _songs.Remove(FindAlbumPaths(tracks)));
    }

    /// <summary>Takes off those of some albums that were played.</summary>
    /// <param name="albumKeys">The keys of the albums. Others stay, also when they were played.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public Task RemovePlayedAlbumsAsync(IReadOnlySet<string> albumKeys)
    {
        ArgumentNullException.ThrowIfNull(albumKeys);
        return ChangeAsync(() => _songs.Remove(ReadAlbums()
            .Where(album => albumKeys.Contains(album.Key) && IsPlayed(album))
            .SelectMany(album => album)
            .Select(song => song.Path)
            .ToList()));
    }

    /// <summary>Gets the saved albums.</summary>
    /// <returns>Whether each album was played, by its key.</returns>
    public Task<IReadOnlyDictionary<string, bool>> GetAlbumsAsync() => Task.Run<IReadOnlyDictionary<string, bool>>(() =>
        ReadAlbums().ToDictionary(album => album.Key, IsPlayed, StringComparer.Ordinal));

    /// <inheritdoc/>
    public void Dispose() => _playback.TrackFinished -= OnTrackFinished;

    private static bool IsPlayed(IEnumerable<SavedSong> album) => album.All(song => song.IsPlayed);

    // Songs that are not in the library now, as when their drive is not connected, are left out but stay saved.
    private ILookup<string, SavedSong> ReadAlbums()
    {
        var songs = _songs.GetSongs();
        return _library.GetTracksByPath(songs.Keys.ToList())
            .ToLookup(track => track.AlbumKey, track => new SavedSong(track.Path, songs[track.Path]), StringComparer.Ordinal);
    }

    private List<string> FindAlbumPaths(IReadOnlyList<Track> tracks)
    {
        var keys = tracks.Select(track => track.AlbumKey).ToHashSet(StringComparer.Ordinal);
        return _library.GetAlbums()
            .Where(album => keys.Contains(album.Key))
            .SelectMany(album => _library.GetAlbumTracks(album.Id))
            .Select(track => track.Path)
            .ToList();
    }

    private async Task ChangeAsync(Action change)
    {
        await Task.Run(change).ConfigureAwait(true);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // async void: event handler. A song that cannot be marked is logged; playback carries on.
    private async void OnTrackFinished(object? sender, TrackFinishedEventArgs e)
    {
        try
        {
            if (await Task.Run(() => _songs.MarkPlayed(e.Track.Path)).ConfigureAwait(true))
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex)
        {
            LogNotMarked(e.Track.Path, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not mark {Path} as played among the songs to listen to")]
    private partial void LogNotMarked(string path, Exception exception);

    private readonly record struct SavedSong(string Path, bool IsPlayed);
}
