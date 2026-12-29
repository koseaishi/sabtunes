namespace Sabtunes.Core.Application.Library;

/// <summary>
/// How the album grid is ordered.
/// </summary>
public enum AlbumSortOrder
{
    /// <summary>By album artist (ignoring a leading "The"), then year, then title.</summary>
    Artist,

    /// <summary>The same from the last artist to the first; each artist's albums stay in order.</summary>
    ArtistDescending,

    /// <summary>Newest release first; albums without a year last.</summary>
    YearNewest,

    /// <summary>Oldest release first; albums without a year last.</summary>
    YearOldest,

    /// <summary>By file format, the lossless ones first, then by artist.</summary>
    Format,
}
