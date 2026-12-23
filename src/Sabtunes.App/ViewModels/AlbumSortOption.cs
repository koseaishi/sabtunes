using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One entry of the album grid's sort menu.
/// </summary>
/// <param name="Order">The order.</param>
/// <param name="Label">The text shown.</param>
public sealed record AlbumSortOption(AlbumSortOrder Order, string Label)
{
    /// <summary>Gets every sort option, in menu order.</summary>
    public static IReadOnlyList<AlbumSortOption> All { get; } =
    [
        new(AlbumSortOrder.Artist, "Artist"),
        new(AlbumSortOrder.Title, "Album"),
        new(AlbumSortOrder.YearNewest, "Newest first"),
        new(AlbumSortOrder.YearOldest, "Oldest first"),
        new(AlbumSortOrder.RecentlyAdded, "Recently added"),
    ];

    /// <summary>Finds the option for a saved order name, or the first option.</summary>
    /// <param name="name">The order's name, as saved in settings.</param>
    /// <returns>The option.</returns>
    public static AlbumSortOption FromName(string? name) =>
        All.FirstOrDefault(option => string.Equals(option.Order.ToString(), name, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
