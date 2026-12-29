using System.Globalization;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;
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
    public static string NewPlaylistName => Phrase.Of("New playlist");

    /// <summary>The name a new auto-playlist starts with.</summary>
    public static string NewAutoPlaylistName => Phrase.Of("New auto-playlist");

    private readonly IPlaylistRepository _playlists;
    private readonly SongRatingService _ratings;
    private readonly PlaylistReader _reader;
    private readonly SemaphoreSlim _edits = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="PlaylistService"/> class.</summary>
    /// <param name="playlists">Stores playlists.</param>
    /// <param name="stats">Stores play counts.</param>
    /// <param name="library">The library.</param>
    /// <param name="ratings">The liked and rated songs.</param>
    /// <param name="sounds">What the songs sound like.</param>
    /// <param name="tags">The songs' tags.</param>
    /// <param name="time">The clock.</param>
    public PlaylistService(
        IPlaylistRepository playlists,
        IPlayStatsRepository stats,
        ILibraryRepository library,
        SongRatingService ratings,
        ISongSoundRepository sounds,
        SongTagService tags,
        TimeProvider time)
    {
        _playlists = playlists;
        _ratings = ratings;
        _reader = new PlaylistReader(playlists, stats, library, ratings, sounds, tags, time);
        _ratings.RatingsChanged += OnRatingsChanged;
    }

    /// <summary>Raised when playlists are created, renamed or deleted.</summary>
    public event EventHandler? PlaylistsChanged;

    /// <summary>Raised when a playlist's songs (or an auto-playlist's rule) changed, also because a song was liked or rated.</summary>
    public event EventHandler<PlaylistChangedEventArgs>? ContentsChanged;

    /// <summary>Gets the playlists in the order they are listed (after <see cref="LoadAsync"/>).</summary>
    public IReadOnlyList<Playlist> Playlists { get; private set; } = [];

    /// <summary>Loads the playlists.</summary>
    /// <returns>A task that completes once <see cref="Playlists"/> is filled.</returns>
    public async Task LoadAsync()
    {
        // Under the edit lock, so a playlist made meanwhile is not lost again.
        await LockedAsync(async () => Playlists = await Task.Run(_playlists.GetPlaylists).ConfigureAwait(true)).ConfigureAwait(true);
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
            var unique = PlaylistNames.MakeUnique(wanted, Playlists);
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
            var unique = PlaylistNames.MakeUnique(name.Trim(), Playlists.Where(item => item.Id != playlist.Id));
            await Task.Run(() => _playlists.Rename(playlist.Id, unique)).ConfigureAwait(true);
            return Change(playlist, current => current with { Name = unique });
        }).ConfigureAwait(true);
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return renamed;
    }

    /// <summary>Changes an auto-playlist's rule. With the same rule its songs stay.</summary>
    /// <param name="playlist">The auto-playlist.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The updated playlist, or the same one when nothing changed.</returns>
    public async Task<Playlist> SetRuleAsync(Playlist playlist, AutoPlaylistRule rule)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(rule);

        // All under the edit lock: a quick second change has to be compared with what the first one left.
        var (updated, isChanged) = await LockedAsync(async () =>
        {
            if (Playlists.FirstOrDefault(item => item.Id == playlist.Id) is { } current && current.Rule == rule)
            {
                return (current, false);
            }

            await Task.Run(() =>
            {
                // What was picked by the old rule.
                _playlists.SetEntryPaths(playlist.Id, []);
                _playlists.SetRule(playlist.Id, rule);
            }).ConfigureAwait(true);
            return (Change(playlist, stored => stored with { Rule = rule }), true);
        }).ConfigureAwait(true);
        if (isChanged)
        {
            PlaylistsChanged?.Invoke(this, EventArgs.Empty);
            ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
        }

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

        // The list changes under the lock too, so that nobody stores songs for a playlist that is gone.
        await LockedAsync(async () =>
        {
            await Task.Run(() => _playlists.Delete(playlist.Id)).ConfigureAwait(true);
            return Playlists = Playlists.Where(item => item.Id != playlist.Id).ToList();
        }).ConfigureAwait(true);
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

    /// <summary>Gets a playlist's songs. An auto-playlist is filled from its rule now, but a shuffled one, a mix, holds the
    /// songs that were picked for it until <see cref="MakeNewMixAsync"/> or another rule.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <returns>The songs.</returns>
    public Task<PlaylistContents> GetContentsAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        if (playlist.Rule is not { } rule)
        {
            return Task.Run(() => _reader.Read(playlist.Id));
        }

        // Under the edit lock: two readers of a new mix must not each pick songs for it.
        return AutoPlaylist.IsShuffled(rule)
            ? RunEditAsync(() => ReadShuffled(playlist.Id, rule))
            : Task.Run(() => _reader.Evaluate(playlist.Id, rule));
    }

    /// <summary>Picks other songs for a shuffled auto-playlist. Those it held are forgotten.</summary>
    /// <param name="playlist">The auto-playlist.</param>
    /// <returns>A task that completes once they are stored.</returns>
    public async Task MakeNewMixAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        if (!playlist.IsAuto)
        {
            throw new InvalidOperationException($"'{playlist.Name}' holds the songs the user put there.");
        }

        await RunEditAsync(() => _playlists.SetEntryPaths(playlist.Id, [])).ConfigureAwait(true);
        ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
    }

    /// <summary>Reads the tags of songs again that are shown already. The songs and their order stay.</summary>
    /// <param name="shown">What is shown.</param>
    /// <returns>The same songs as the library has them now.</returns>
    public Task<PlaylistContents> RefreshTracksAsync(PlaylistContents shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        return Task.Run(() => _reader.RefreshTracks(shown));
    }

    /// <summary>Takes a song out of an auto-playlist for good. In a mix another one takes its place and the rest stays.</summary>
    /// <param name="playlist">The auto-playlist.</param>
    /// <param name="path">The song's file.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public async Task TakeOutAsync(Playlist playlist, string path)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        await RunEditAsync(() => _playlists.AddRemovedPath(playlist.Id, path)).ConfigureAwait(true);
        ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
    }

    /// <summary>Lets the songs the user took out of an auto-playlist be picked again. A mix stays as it is.</summary>
    /// <param name="playlist">The auto-playlist.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public async Task RestoreRemovedAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        await RunEditAsync(() => _playlists.ClearRemovedPaths(playlist.Id)).ConfigureAwait(true);
        ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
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
    public void Dispose()
    {
        _ratings.RatingsChanged -= OnRatingsChanged;
        _edits.Dispose();
    }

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

    private Task<T> RunEditAsync<T>(Func<T> edit) => LockedAsync(() => Task.Run(edit));

    // Called under the edit lock. The rule may have changed, or the playlist gone, while this waited for it.
    private PlaylistContents ReadShuffled(long playlistId, AutoPlaylistRule askedRule)
    {
        var current = Playlists.FirstOrDefault(item => item.Id == playlistId)?.Rule;
        return current is not null && AutoPlaylist.IsShuffled(current)
            ? _reader.ReadMix(playlistId, current)
            : _reader.Evaluate(playlistId, current ?? askedRule);
    }

    private void OnRatingsChanged(object? sender, EventArgs e)
    {
        foreach (var playlist in Playlists.Where(playlist => playlist.Rule is { } rule && AutoPlaylist.FollowsRatings(rule)))
        {
            ContentsChanged?.Invoke(this, new PlaylistChangedEventArgs(playlist.Id));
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
