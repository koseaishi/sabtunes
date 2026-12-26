using Sabtunes.Core.Application.Scrobbling;

namespace Sabtunes.Tests.Fakes;

/// <summary>Plays kept in memory. Like the database, it can be used from several threads.</summary>
internal sealed class InMemoryPendingScrobbles : IPendingScrobbles
{
    private readonly SortedDictionary<long, Scrobble> _scrobbles = [];
    private readonly object _gate = new();
    private long _lastId;

    public void Add(Scrobble scrobble)
    {
        lock (_gate)
        {
            _scrobbles.Add(++_lastId, scrobble);
        }
    }

    public IReadOnlyList<(long Id, Scrobble Scrobble)> GetOldest(int limit)
    {
        lock (_gate)
        {
            return _scrobbles.Take(limit).Select(entry => (entry.Key, entry.Value)).ToList();
        }
    }

    public void Remove(IReadOnlyCollection<long> ids)
    {
        lock (_gate)
        {
            foreach (var id in ids)
            {
                _scrobbles.Remove(id);
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _scrobbles.Clear();
        }
    }

    public int Count()
    {
        lock (_gate)
        {
            return _scrobbles.Count;
        }
    }
}
