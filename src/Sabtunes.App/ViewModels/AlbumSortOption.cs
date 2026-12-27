using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One of the orders the sort button goes through.
/// </summary>
/// <param name="Order">The order.</param>
/// <param name="Label">The text on the button.</param>
/// <param name="AlbumHint">What it does to the albums.</param>
/// <param name="ArtistHint">What it does to the artists.</param>
public sealed record AlbumSortOption(AlbumSortOrder Order, string Label, string AlbumHint, string ArtistHint)
{
    /// <summary>Gets every order, in the order of the clicks.</summary>
    public static IReadOnlyList<AlbumSortOption> All { get; } =
    [
        new(AlbumSortOrder.Artist, "A–Z", "By artist, A to Z", "By name, A to Z"),
        new(AlbumSortOrder.ArtistDescending, "Z–A", "By artist, Z to A", "By name, Z to A"),
        new(AlbumSortOrder.YearOldest, "0–9", "By year, oldest first", "By number of albums, fewest first"),
        new(AlbumSortOrder.YearNewest, "9–0", "By year, newest first", "By number of albums, most first"),
    ];

    /// <summary>Gets the order the next click changes to.</summary>
    public AlbumSortOption Next => All[(Index + 1) % All.Count];

    /// <summary>Gets the order the next right click changes to.</summary>
    public AlbumSortOption Previous => All[(Index + All.Count - 1) % All.Count];

    private int Index => All.ToList().IndexOf(this);

    /// <summary>Finds the option for a saved order name, or the first option.</summary>
    /// <param name="name">The order's name, as saved in settings.</param>
    /// <returns>The option.</returns>
    public static AlbumSortOption FromName(string? name) =>
        All.FirstOrDefault(option => string.Equals(option.Order.ToString(), name, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
