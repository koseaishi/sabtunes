using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Finds the songs a playlist holds: those stored for it, or those its rule picks. Blocks while it reads the database.
/// </summary>
/// <param name="playlists">Stores playlists.</param>
/// <param name="stats">Stores play counts.</param>
/// <param name="library">The library.</param>
/// <param name="ratings">The liked and rated songs.</param>
/// <param name="sounds">What the songs sound like.</param>
/// <param name="tags">The songs' tags.</param>
/// <param name="time">The clock.</param>
internal sealed class PlaylistReader(
    IPlaylistRepository playlists,
    IPlayStatsRepository stats,
    ILibraryRepository library,
    SongRatingService ratings,
    ISongSoundRepository sounds,
    SongTagService tags,
    TimeProvider time)
{
    /// <summary>Reads the songs stored for a playlist.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <returns>The songs.</returns>
    public PlaylistContents Read(long playlistId)
    {
        var paths = playlists.GetEntryPaths(playlistId);
        var found = FindTracks(paths);
        var entries = paths
            .Select((path, position) => found.TryGetValue(path, out var track) ? new PlaylistEntry(position, track) : null)
            .OfType<PlaylistEntry>()
            .ToList();
        var missing = paths.Where(path => !found.ContainsKey(path)).ToList();
        return new PlaylistContents(entries, missing, stats.GetPlayStats());
    }

    /// <summary>Picks the songs of an auto-playlist by its rule.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="rule">Its rule.</param>
    /// <returns>The songs.</returns>
    public PlaylistContents Evaluate(long playlistId, AutoPlaylistRule rule)
    {
        var tracks = library.GetAllTracks();
        var removed = playlists.GetRemovedPaths(playlistId);
        var facts = GetFacts(rule) with { LeftOut = SongReplacement.WithCopies(tracks, removed) };
        var picked = AutoPlaylist.Evaluate(rule, tracks, facts, Random.Shared);
        return new PlaylistContents(ToEntries(picked), [], facts.Stats, removed.Count);
    }

    /// <summary>Reads the songs stored for a mix. Songs are picked and stored for it when it has none, and for the places of
    /// those that were taken out. Only one caller at a time.</summary>
    /// <param name="playlistId">The mix.</param>
    /// <param name="rule">Its rule.</param>
    /// <returns>The songs.</returns>
    public PlaylistContents ReadMix(long playlistId, AutoPlaylistRule rule)
    {
        // Nothing matched so far, or no songs were picked yet.
        if (playlists.GetEntryPaths(playlistId).Count == 0)
        {
            var picked = Evaluate(playlistId, rule);
            playlists.SetEntryPaths(playlistId, picked.Entries.Select(entry => entry.Track.Path).ToList());
            return picked;
        }

        var removed = playlists.GetRemovedPaths(playlistId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mix = Read(playlistId);
        if (mix.Entries.Any(entry => removed.Contains(entry.Track.Path)))
        {
            FillPlaces(playlistId, rule, mix.Entries, removed);
            mix = Read(playlistId);
        }

        return mix with { RemovedCount = removed.Count };
    }

    /// <summary>Reads the tags of songs again.</summary>
    /// <param name="shown">The songs as they were.</param>
    /// <returns>The same songs as the library has them now.</returns>
    public PlaylistContents RefreshTracks(PlaylistContents shown)
    {
        var found = FindTracks(shown.Entries.Select(entry => entry.Track.Path));
        var entries = shown.Entries.Select(entry => entry with { Track = found.GetValueOrDefault(entry.Track.Path, entry.Track) });
        return shown with { Entries = entries.ToList() };
    }

    private static List<PlaylistEntry> ToEntries(IEnumerable<Track> tracks) =>
        tracks.Select((track, position) => new PlaylistEntry(position, track)).ToList();

    private Dictionary<string, Track> FindTracks(IEnumerable<string> paths) =>
        library.GetTracksByPath(paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            .ToDictionary(track => track.Path, StringComparer.OrdinalIgnoreCase);

    // Finds other songs for the places of those that were taken out. Without one, the place goes.
    private void FillPlaces(long playlistId, AutoPlaylistRule rule, IReadOnlyList<PlaylistEntry> entries, HashSet<string> removed)
    {
        var all = library.GetAllTracks();
        var facts = GetFacts(rule) with { LeftOut = SongReplacement.WithCopies(all, removed) };
        var paths = playlists.GetEntryPaths(playlistId).ToList<string?>();
        var tracks = entries.Select(entry => entry.Track).ToList();
        foreach (var entry in entries.Where(entry => removed.Contains(entry.Track.Path)))
        {
            var found = SongReplacement.Find(rule, all, tracks, facts, Random.Shared);
            paths[entry.Position] = found?.Path;
            tracks.Remove(entry.Track);
            if (found is not null)
            {
                tracks.Add(found);
            }
        }

        playlists.SetEntryPaths(playlistId, paths.OfType<string>().ToList());
    }

    private AutoPlaylistFacts GetFacts(AutoPlaylistRule rule) => new()
    {
        NowUtc = time.GetUtcNow().UtcDateTime,
        AlbumAddedUtc = library.GetAlbums().ToDictionary(
            album => album.Key,
            album => new DateTime(album.DateAddedTicks, DateTimeKind.Utc),
            StringComparer.Ordinal),
        Stats = stats.GetPlayStats(),
        Ratings = ratings.Ratings,
        Sounds = rule.Mood == SongMood.Any ? new Dictionary<string, SongSound>() : sounds.GetSounds(),
        Tags = rule.Mood == SongMood.Any && string.IsNullOrWhiteSpace(rule.Tags) ? SongTags.None : tags.GetTags(),
    };
}
