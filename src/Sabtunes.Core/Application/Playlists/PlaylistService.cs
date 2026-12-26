using System.Globalization;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Playlists and auto-playlists: the list, their songs, and edits to them.
/// </summary>
/// <remarks>
/// Use it from the UI thread: its events are raised there, and its awaits resume there
/// (<c>ConfigureAwait(true)</c>). Database work runs on the thread pool, one edit at a time, so two quick edits
/// to the same playlist can never overwrite each other.
/// </remarks>
public sealed class PlaylistService : IDisposable
{
    /// <summary>The name a new playlist starts with.</summary>
    public const string NewPlaylistName = "New playlist";

    /// <summary>The name a new auto-playlist starts with.</summary>
    public const string NewAutoPlaylistName = "New auto-playlist";

    private readonly IPlaylistRepository _playlists;
    private readonly IPlayStatsRepository _stats;
    private readonly ILibraryRepository _library;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _edits = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="PlaylistService"/> class.</summary>
    /// <param name="playlists">Stores playlists.</param>
    /// <param name="stats">Stores play counts.</param>
    /// <param name="library">The library.</param>
    /// <param name="time">The clock.</param>
    public PlaylistService(IPlaylistRepository playlists, IPlayStatsRepository stats, ILibraryRepository library, TimeProvider time)
    {
        _playlists = playlists;
        _stats = stats;
        _library = library;
        _time = time;
    }

    /// <summary>Raised when playlists are created, renamed or deleted.</summary>
    public event EventHandler? PlaylistsChanged;

    /// <summary>Raised when a playlist's songs (or an auto-playlist's rule) changed.</summary>
    public event EventHandler<PlaylistChangedEventArgs>? ContentsChanged;

    /// <summary>Gets the playlists in the order they are listed (after <see cref="LoadAsync"/>).</summary>
    public IReadOnlyList<Playlist> Playlists { get; private set; } = [];

    /// <summary>Loads the playlists.</summary>
    /// <returns>A task that completes once <see cref="Playlists"/> is filled.</returns>
    public async Task LoadAsync()
    {
        Playlists = await Task.Run(_playlists.GetPlaylists).ConfigureAwait(true);
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Creates a playlist with a name not used yet.</summary>
    /// <param name="name">The name; <see langword="null"/> for "New playlist" (or "New auto-playlist").</param>
    /// <param name="rule">The rule of an auto-playlist, or <see langword="null"/> for a normal one.</param>
    /// <returns>The new playlist.</returns>
    public async Task<Playlist> CreateAsync(string? name = null, AutoPlaylistRule? rule = null)
    {
        var wanted = string.IsNullOrWhiteSpace(name) ? (rule is null ? NewPlaylistName : NewAutoPlaylistName) : name.Trim();

        // The name is picked and the list updated under the edit lock, so two quick creates never share a name.
        var playlist = await LockedAsync(async () =>
        {
            var unique = UniqueName(wanted);
            var created = await Task.Run(() => _playlists.Create(unique, rule)).ConfigureAwait(true);
            Playlists = [.. Playlists, created];
            return created;
        }).ConfigureAwait(true);
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return playlist;
    }

    /// <summary>Renames a playlist. A blank name is ignored; a taken one gets a number.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <param name="name">The new name.</param>
    /// <returns>The renamed playlist, or the same one when nothing changed.</returns>
    public async Task<Playlist> RenameAsync(Playlist playlist, string name)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        if (string.IsNullOrWhiteSpace(name) || string.Equals(name.Trim(), playlist.Name, StringComparison.Ordinal))
        {
            return playlist;
        }

        var renamed = await LockedAsync(async () =>
        {
            var unique = UniqueName(name.Trim(), except: playlist.Id);
            await Task.Run(() => _playlists.Rename(playlist.Id, unique)).ConfigureAwait(true);
            return Change(playlist, current => current with { Name = unique });
        }).ConfigureAwait(true);
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return renamed;
    }

    /// <summary>Changes an auto-playlist's rule.</summary>
    /// <param name="playlist">The auto-playlist.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The updated playlist.</returns>
    public async Task<Playlist> SetRuleAsync(Playlist playlist, AutoPlaylistRule rule)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(rule);

        await RunEditAsync(() => _playlists.SetRule(playlist.Id, rule)).ConfigureAwait(true);
        var updated = Change(playlist, current => current with { Rule = rule });
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
        return updated;
    }

    /// <summary>Changes the picture a playlist is shown with.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <param name="path">The image file, or <see langword="null"/> for its songs' covers.</param>
    /// <returns>A task that completes once it is stored.</returns>
    public async Task SetPictureAsync(Playlist playlist, string? path)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        await RunEditAsync(() => _playlists.SetPicture(playlist.Id, path)).ConfigureAwait(true);
        Change(playlist, current => current with { PicturePath = path });
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Deletes a playlist.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <returns>A task that completes once it is gone.</returns>
    public async Task DeleteAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        await RunEditAsync(() => _playlists.Delete(playlist.Id)).ConfigureAwait(true);
        Playlists = Playlists.Where(item => item.Id != playlist.Id).ToList();
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moves playlists in the list, keeping their order.</summary>
    /// <param name="moving">The playlists to move.</param>
    /// <param name="index">The drop position in the list before moving; past the end appends.</param>
    /// <returns>A task that completes once stored.</returns>
    public async Task MoveAsync(IReadOnlyCollection<Playlist> moving, int index)
    {
        ArgumentNullException.ThrowIfNull(moving);

        var ids = moving.Select(playlist => playlist.Id).ToHashSet();
        var changed = await LockedAsync(async () =>
        {
            var positions = Playlists.Select((playlist, position) => (playlist, position))
                .Where(pair => ids.Contains(pair.playlist.Id))
                .Select(pair => pair.position)
                .ToList();
            var keys = Playlists.Select(playlist => playlist.Id.ToString(CultureInfo.InvariantCulture)).ToList();
            var byKey = Playlists.ToDictionary(playlist => playlist.Id.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal);
            var reordered = PlaylistEdits.Move(keys, positions, index).Select(key => byKey[key]).ToList();
            if (reordered.SequenceEqual(Playlists))
            {
                return false;
            }

            await Task.Run(() => _playlists.SetOrder(reordered.Select(playlist => playlist.Id).ToList())).ConfigureAwait(true);
            Playlists = reordered;
            return true;
        }).ConfigureAwait(true);

        if (changed)
        {
            PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Gets a playlist's songs; an auto-playlist is filled from its rule now.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <returns>The songs.</returns>
    public Task<PlaylistContents> GetContentsAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        return Task.Run(() => playlist.Rule is { } rule ? Evaluate(rule) : Read(playlist.Id));
    }

    /// <summary>Adds songs to a playlist. Auto-playlists cannot be edited by hand.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <param name="tracks">The songs.</param>
    /// <param name="index">Where in its entry list; past the end appends.</param>
    /// <returns>A task that completes once they are stored.</returns>
    public Task AddAsync(Playlist playlist, IReadOnlyList<Track> tracks, int index = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        var paths = tracks.Select(track => track.Path).ToList();
        return EditEntriesAsync(playlist, [], entries => PlaylistEdits.Insert(entries, paths, index));
    }

    /// <summary>
    /// Removes entries from a playlist. Nothing changes when the playlist changed since the entries were read
    /// (a quick second edit before the list refreshed), so the wrong songs are never removed.
    /// </summary>
    /// <param name="playlist">The playlist.</param>
    /// <param name="entries">The entries, as <see cref="GetContentsAsync"/> gave them.</param>
    /// <returns>Whether the entries were removed.</returns>
    public Task<bool> RemoveAsync(Playlist playlist, IReadOnlyCollection<PlaylistEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var positions = entries.Select(entry => entry.Position).ToList();
        return EditEntriesAsync(playlist, entries, stored => PlaylistEdits.Remove(stored, positions));
    }

    /// <summary>Moves entries within a playlist, keeping their order. Refused like <see cref="RemoveAsync"/>.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <param name="entries">The entries, as <see cref="GetContentsAsync"/> gave them.</param>
    /// <param name="index">The drop position in the entry list before moving.</param>
    /// <returns>Whether the entries were moved.</returns>
    public Task<bool> MoveAsync(Playlist playlist, IReadOnlyCollection<PlaylistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var positions = entries.Select(entry => entry.Position).ToList();
        return EditEntriesAsync(playlist, entries, stored => PlaylistEdits.Move(stored, positions, index));
    }

    /// <summary>Creates a playlist from files listed elsewhere (an imported .m3u8).</summary>
    /// <param name="name">The name.</param>
    /// <param name="paths">The file paths.</param>
    /// <returns>The new playlist.</returns>
    public async Task<Playlist> ImportAsync(string name, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var playlist = await CreateAsync(name).ConfigureAwait(true);
        await RunEditAsync(() => _playlists.SetEntryPaths(playlist.Id, paths)).ConfigureAwait(true);
        ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
        return playlist;
    }

    /// <inheritdoc/>
    public void Dispose() => _edits.Dispose();

    // Edits the stored entry list. Every expected entry must still be where it was read, or nothing is written;
    // either way listeners reload, so the screen catches up.
    private async Task<bool> EditEntriesAsync(
        Playlist playlist,
        IReadOnlyCollection<PlaylistEntry> expected,
        Func<IReadOnlyList<string>, IReadOnlyList<string>> edit)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        if (playlist.IsAuto)
        {
            throw new InvalidOperationException($"'{playlist.Name}' is an auto-playlist; change its rule instead.");
        }

        var edited = await RunEditAsync(() =>
        {
            var stored = _playlists.GetEntryPaths(playlist.Id);
            var isCurrent = expected.All(entry => entry.Position < stored.Count
                && string.Equals(stored[entry.Position], entry.Track.Path, StringComparison.OrdinalIgnoreCase));
            if (isCurrent)
            {
                _playlists.SetEntryPaths(playlist.Id, edit(stored));
            }

            return isCurrent;
        }).ConfigureAwait(true);
        ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
        return edited;
    }

    private async Task<T> LockedAsync<T>(Func<Task<T>> work)
    {
        await _edits.WaitAsync().ConfigureAwait(true);
        try
        {
            return await work().ConfigureAwait(true);
        }
        finally
        {
            _edits.Release();
        }
    }

    private async Task RunEditAsync(Action edit) => await RunEditAsync(() =>
    {
        edit();
        return true;
    }).ConfigureAwait(true);

    private async Task<T> RunEditAsync<T>(Func<T> edit)
    {
        await _edits.WaitAsync().ConfigureAwait(true);
        try
        {
            return await Task.Run(edit).ConfigureAwait(true);
        }
        finally
        {
            _edits.Release();
        }
    }

    private PlaylistContents Read(long playlistId)
    {
        var paths = _playlists.GetEntryPaths(playlistId);
        var found = _library.GetTracksByPath(paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            .ToDictionary(track => track.Path, StringComparer.OrdinalIgnoreCase);
        var entries = paths
            .Select((path, position) => found.TryGetValue(path, out var track) ? new PlaylistEntry(position, track) : null)
            .OfType<PlaylistEntry>()
            .ToList();
        var missing = paths.Where(path => !found.ContainsKey(path)).ToList();
        return new PlaylistContents(entries, missing, _stats.GetPlayStats());
    }

    private PlaylistContents Evaluate(AutoPlaylistRule rule)
    {
        var added = _library.GetAlbums().ToDictionary(
            album => album.Key,
            album => new DateTime(album.DateAddedTicks, DateTimeKind.Utc),
            StringComparer.Ordinal);
        var stats = _stats.GetPlayStats();
        var tracks = AutoPlaylist.Evaluate(rule, _library.GetAllTracks(), added, stats, _time.GetUtcNow().UtcDateTime, Random.Shared);
        return new PlaylistContents(tracks.Select((track, position) => new PlaylistEntry(position, track)).ToList(), [], stats);
    }

    private string UniqueName(string name, long except = -1)
    {
        bool Taken(string candidate) =>
            Playlists.Any(item => item.Id != except && string.Equals(item.Name, candidate, StringComparison.OrdinalIgnoreCase));

        if (!Taken(name))
        {
            return name;
        }

        for (var number = 2; ; number++)
        {
            var candidate = string.Create(CultureInfo.InvariantCulture, $"{name} {number}");
            if (!Taken(candidate))
            {
                return candidate;
            }
        }
    }

    // Changes the playlist as it is now: the caller's copy may be from before another edit.
    private Playlist Change(Playlist playlist, Func<Playlist, Playlist> change)
    {
        var changed = change(Playlists.FirstOrDefault(item => item.Id == playlist.Id) ?? playlist);
        Playlists = Playlists.Select(item => item.Id == playlist.Id ? changed : item).ToList();
        return changed;
    }
}
