using System.Collections.Concurrent;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeThumbnailStore : IThumbnailStore
{
    public ConcurrentDictionary<string, ThumbnailSaveResult> ResultsByKey { get; } = new();

    public ConcurrentDictionary<string, bool> Existing { get; } = new();

    public string GetThumbnailPath(string albumKey) => albumKey + ".jpg";

    public ThumbnailSaveResult Save(string albumKey, byte[] imageBytes)
    {
        var result = ResultsByKey.GetValueOrDefault(albumKey, ThumbnailSaveResult.Saved);
        if (result == ThumbnailSaveResult.Saved)
        {
            Existing[albumKey] = true;
        }

        return result;
    }

    public bool Delete(string albumKey) => Existing.TryRemove(albumKey, out _);
}
