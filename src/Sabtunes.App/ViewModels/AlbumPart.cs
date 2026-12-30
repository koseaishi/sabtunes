namespace Sabtunes.App.ViewModels;

/// <summary>
/// What the album panel shows: a whole album, or only the songs of it that a playlist has.
/// </summary>
public sealed class AlbumPart
{
    private readonly HashSet<string> _paths;

    /// <summary>Picks songs of an album.</summary>
    /// <param name="album">The album.</param>
    /// <param name="paths">The files of the songs; none for the whole album.</param>
    public AlbumPart(AlbumTileViewModel album, IEnumerable<string> paths)
    {
        Album = album;
        _paths = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public AlbumTileViewModel Album { get; }

    /// <summary>Gets a value indicating whether it is the whole album.</summary>
    public bool IsWhole => _paths.Count == 0;

    /// <summary>Takes a whole album.</summary>
    /// <param name="album">The album.</param>
    /// <returns>All of it.</returns>
    public static AlbumPart Whole(AlbumTileViewModel album) => new(album, []);

    /// <summary>Tells whether a song belongs to it.</summary>
    /// <param name="path">The song's file.</param>
    /// <returns>Whether it is to be shown.</returns>
    public bool Has(string path) => IsWhole || _paths.Contains(path);

    /// <summary>Tells whether both show the same.</summary>
    /// <param name="other">The other one.</param>
    /// <returns>Whether album and songs are the same.</returns>
    public bool IsSameAs(AlbumPart? other) => other is not null && Album == other.Album && _paths.SetEquals(other._paths);

    /// <summary>Picks the same songs from the album as it is after a scan.</summary>
    /// <param name="album">The album now.</param>
    /// <returns>The same part of it.</returns>
    public AlbumPart In(AlbumTileViewModel album) => new(album, _paths);
}
