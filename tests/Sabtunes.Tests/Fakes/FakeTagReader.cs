using System.Collections.Concurrent;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeTagReader : ITagReader
{
    public HashSet<string> BrokenPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    // Damaged tags make TagLib# throw arbitrary exceptions, not just its own types.
    public HashSet<string> CrashingPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ConcurrentBag<string> ReadPaths { get; } = [];

    /// <summary>Gets the tags to return for a path instead of the default ones.</summary>
    public ConcurrentDictionary<string, TrackTags> Tags { get; } = new(StringComparer.OrdinalIgnoreCase);

    public TrackTags Read(string path)
    {
        ReadPaths.Add(path);
        if (BrokenPaths.Contains(path))
        {
            throw new TagReadException(path, "corrupt", new InvalidDataException("corrupt"));
        }

        if (CrashingPaths.Contains(path))
        {
            throw new FormatException("damaged frame");
        }

        return Tags.TryGetValue(path, out var tags) ? tags : new TrackTags
        {
            Title = Path.GetFileNameWithoutExtension(path),
            Artist = "Artist",
            Album = "Album",
        };
    }
}
