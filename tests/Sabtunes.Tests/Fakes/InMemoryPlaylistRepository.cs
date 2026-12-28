using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Fakes;

/// <summary>Playlists and play counts kept in memory.</summary>
internal sealed class InMemoryPlaylistRepository : IPlaylistRepository, IPlayStatsRepository
{
    private readonly List<Playlist> _playlists = [];
    private readonly Dictionary<long, List<string>> _entries = [];
    private readonly HashSet<(long Id, string Path)> _removed = [];
    private readonly Dictionary<string, TrackPlayStats> _stats = new(StringComparer.OrdinalIgnoreCase);
    private long _nextId = 1;

    public IReadOnlyList<Playlist> GetPlaylists() => _playlists.ToList();

    public Playlist Create(string name, AutoPlaylistRule? rule)
    {
        var playlist = new Playlist(_nextId++, name, rule);
        _playlists.Add(playlist);
        return playlist;
    }

    public void Rename(long id, string name) => Replace(id, playlist => playlist with { Name = name });

    public void SetRule(long id, AutoPlaylistRule rule) => Replace(id, playlist => playlist with { Rule = rule });

    public void SetPicture(long id, string? path) => Replace(id, playlist => playlist with { PicturePath = path });

    public void SetOrder(IReadOnlyList<long> ids)
    {
        var byId = _playlists.ToDictionary(playlist => playlist.Id);
        _playlists.Clear();
        _playlists.AddRange(ids.Select(id => byId[id]));
    }

    public void Delete(long id)
    {
        _playlists.RemoveAll(playlist => playlist.Id == id);
        _entries.Remove(id);
        ClearRemovedPaths(id);
    }

    public IReadOnlyList<string> GetEntryPaths(long id) => _entries.TryGetValue(id, out var paths) ? paths.ToList() : [];

    public void SetEntryPaths(long id, IReadOnlyList<string> paths) => _entries[id] = paths.ToList();

    public IReadOnlyList<string> GetRemovedPaths(long id) => _removed.Where(song => song.Id == id).Select(song => song.Path).ToList();

    public void AddRemovedPath(long id, string path) => _removed.Add((id, path));

    public void ClearRemovedPaths(long id) => _removed.RemoveWhere(song => song.Id == id);

    // Plays are recorded from background threads, two at a time when tracks finish right after each other.
    public void RecordPlay(string path, DateTime playedUtc)
    {
        lock (_stats)
        {
            _stats[path] = new TrackPlayStats((_stats.TryGetValue(path, out var stats) ? stats.PlayCount : 0) + 1, playedUtc);
        }
    }

    public IReadOnlyDictionary<string, TrackPlayStats> GetPlayStats()
    {
        lock (_stats)
        {
            return new Dictionary<string, TrackPlayStats>(_stats, StringComparer.OrdinalIgnoreCase);
        }
    }

    private void Replace(long id, Func<Playlist, Playlist> change)
    {
        var index = _playlists.FindIndex(playlist => playlist.Id == id);
        _playlists[index] = change(_playlists[index]);
    }
}
