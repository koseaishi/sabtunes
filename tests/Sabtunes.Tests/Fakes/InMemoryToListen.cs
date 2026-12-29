using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Tests.Fakes;

internal sealed class InMemoryToListen : IToListenRepository
{
    private readonly Dictionary<string, bool> _songs = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, bool> GetSongs() => _songs.ToDictionary(StringComparer.OrdinalIgnoreCase);

    public void Save(IReadOnlyCollection<string> paths)
    {
        foreach (var path in paths)
        {
            _songs[path] = false;
        }
    }

    public bool MarkPlayed(string path)
    {
        if (!_songs.TryGetValue(path, out var isPlayed) || isPlayed)
        {
            return false;
        }

        return _songs[path] = true;
    }

    public void Remove(IReadOnlyCollection<string> paths)
    {
        foreach (var path in paths)
        {
            _songs.Remove(path);
        }
    }
}
