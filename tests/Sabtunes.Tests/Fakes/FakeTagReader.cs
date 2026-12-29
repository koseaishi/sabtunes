using System.Collections.Concurrent;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeTagReader : ITagReader
{
    public HashSet<string> BrokenPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    // Damaged tags make TagLib# throw arbitrary exceptions, not just its own types.
    public HashSet<string> CrashingPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ConcurrentBag<string> ReadPaths { get; } = [];

    /// <summary>Gets the tags to return for a path instead of the default ones.</summary>
    public ConcurrentDictionary<string, TrackTags> Tags { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets or sets what tells the format of a file.</summary>
    public Func<string, AudioFormats> FormatOf { get; set; } = _ => AudioFormats.None;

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

        var tags = Tags.TryGetValue(path, out var known) ? known : new TrackTags
        {
            Title = Path.GetFileNameWithoutExtension(path),
            Artist = "Artist",
            Album = "Album",
        };
        return tags with { Format = FormatOf(path) };
    }
}
