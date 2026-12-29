using System.Collections.Concurrent;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Fakes;

/// <summary>Keeps graphs in memory. Every file exists in the version of <see cref="Stamp"/>, or none does.</summary>
internal sealed class FakeSoundGraphStore : ISoundGraphStore
{
    private readonly ConcurrentDictionary<string, (FileStamp Stamp, SoundGraph Graph)> _graphs = new();

    public FileStamp? Stamp { get; set; } = new FileStamp(100, DateTime.UnixEpoch);

    public List<string> Deleted { get; } = [];

    public DateTime? LastCleanUp { get; set; }

    public List<DateTime> CleanUps { get; } = [];

    public bool Contains(string path) => _graphs.ContainsKey(path);

    public FileStamp? FindStamp(string path) => Stamp;

    public bool Contains(string path, FileStamp stamp) => Load(path, stamp) is not null;

    public SoundGraph? Load(string path, FileStamp stamp) =>
        _graphs.TryGetValue(path, out var stored) && stored.Stamp == stamp ? stored.Graph : null;

    public void Save(string path, FileStamp stamp, SoundGraph graph) => _graphs[path] = (stamp, graph);

    public void Delete(IReadOnlyCollection<string> paths) => Deleted.AddRange(paths);

    public void DeleteOthers(IReadOnlyCollection<string> paths)
    {
        foreach (var path in _graphs.Keys.Except(paths))
        {
            _graphs.TryRemove(path, out _);
        }
    }

    public DateTime? FindLastCleanUp() => LastCleanUp;

    public int DeleteUnused(DateTime limitUtc, CancellationToken cancellationToken)
    {
        CleanUps.Add(limitUtc);
        return 0;
    }
}
