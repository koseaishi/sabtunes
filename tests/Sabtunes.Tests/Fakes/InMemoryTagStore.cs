using Sabtunes.Core.Application.Tags;

namespace Sabtunes.Tests.Fakes;

/// <summary>Files that exist only as their tags.</summary>
internal sealed class InMemoryTagStore : ITagStore, IDisposable
{
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Gets what writes wait for; open unless a test closes it.</summary>
    public ManualResetEventSlim Gate { get; } = new(initialState: true);

    public Dictionary<string, FileTags> Files { get; } = [];

    /// <summary>Gets the files that cannot be changed.</summary>
    public HashSet<string> LockedPaths { get; } = [];

    /// <summary>Gets the files that make the tag library fail in a way nobody planned for.</summary>
    public HashSet<string> CrashingPaths { get; } = [];

    public List<(string Path, TagEdit Edit)> Writes { get; } = [];

    public void Add(string path, byte[]? cover = null, params (TagField Field, string Value)[] values) =>
        Files[path] = new FileTags(
            Enum.GetValues<TagField>().ToDictionary(
                field => field,
                field => values.FirstOrDefault(value => value.Field == field).Value ?? ""),
            cover);

    public FileTags Read(string path) => CrashingPaths.Contains(path) ? throw new FormatException("damaged frame") : Files[path];

    public void Dispose() => Gate.Dispose();

    public void Write(string path, TagEdit edit)
    {
        Gate.Wait(GateTimeout);
        if (LockedPaths.Contains(path))
        {
            throw new TagWriteException("locked");
        }

        Writes.Add((path, edit));
        var values = new Dictionary<TagField, string>(Files[path].Values);
        foreach (var (field, value) in edit.Values)
        {
            values[field] = value;
        }

        Files[path] = new FileTags(values, edit.Cover is { } cover ? cover.Image : Files[path].Cover);
    }
}
