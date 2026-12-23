using System.Collections.Concurrent;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeArtworkReader : IArtworkReader
{
    public ConcurrentDictionary<string, byte[]> Covers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> CrashingPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public byte[]? ReadCover(string trackPath)
    {
        if (CrashingPaths.Contains(trackPath))
        {
            throw new InvalidOperationException("damaged picture frame");
        }

        return Covers.TryGetValue(trackPath, out var cover) ? cover : null;
    }
}
