namespace Sabtunes.Core.Application.Library;

/// <summary>
/// How a page of albums, artists or songs is shown.
/// </summary>
public sealed record PageView
{
    /// <summary>With fewer albums or artists than this, headers take more room than they help.</summary>
    public const int FewestForGroups = 20;

    /// <summary>Gets the order, or <see langword="null"/> for a playlist's own.</summary>
    public AlbumSortOrder? Order { get; init; }

    /// <summary>Gets whether letters or years divide the page.</summary>
    public bool ShowsGroups { get; init; } = true;

    /// <summary>Gets whether a page with few albums or artists is not divided.</summary>
    public bool SkipsFewGroups { get; init; } = true;

    /// <summary>Gets whether a playlist shows its albums instead of its songs. Pages with albums always do.</summary>
    public bool ShowsAlbums { get; init; }

    /// <summary>Tells whether a page is divided.</summary>
    /// <param name="count">How many albums or artists it has.</param>
    /// <returns><see langword="true"/> when it gets headers.</returns>
    public bool HasGroups(int count) => ShowsGroups && (!SkipsFewGroups || count >= FewestForGroups);
}
