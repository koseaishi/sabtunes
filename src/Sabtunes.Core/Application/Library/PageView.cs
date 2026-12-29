using System.Text.Json.Serialization;
using Sabtunes.Core.Domain;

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

    /// <summary>Gets the order of a page with artists, which have no format of their own.</summary>
    [JsonIgnore]
    public AlbumSortOrder ArtistOrder => Order is null or AlbumSortOrder.Format ? AlbumSortOrder.Artist : Order.Value;

    /// <summary>Gets the formats a page with albums or artists is limited to, or <see cref="AudioFormats.None"/> for any.</summary>
    public AudioFormats Formats { get; init; }

    /// <summary>Gets whether letters, years or formats divide the page.</summary>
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
