using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One of the orders a page can have.
/// </summary>
/// <param name="Order">The order.</param>
/// <param name="Label">The text on the button.</param>
/// <param name="AlbumHint">What it does to the albums.</param>
/// <param name="ArtistHint">What it does to the artists, or <see langword="null"/> when they do not have it.</param>
public sealed record AlbumSortOption(AlbumSortOrder Order, string Label, string AlbumHint, string? ArtistHint)
{
    /// <summary>Gets every order, as they are listed.</summary>
    public static IReadOnlyList<AlbumSortOption> All { get; } =
    [
        new(AlbumSortOrder.Artist, "A–Z", "By artist, A to Z", "By name, A to Z"),
        new(AlbumSortOrder.ArtistDescending, "Z–A", "By artist, Z to A", "By name, Z to A"),
        new(AlbumSortOrder.YearOldest, "0–9", "By year, oldest first", "By number of albums, fewest first"),
        new(AlbumSortOrder.YearNewest, "9–0", "By year, newest first", "By number of albums, most first"),
        new(AlbumSortOrder.Format, "Format", "By file format, lossless first", null),
    ];
}
