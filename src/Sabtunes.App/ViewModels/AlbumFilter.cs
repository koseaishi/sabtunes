using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Which albums the grid shows, and how.
/// </summary>
/// <param name="Search">What to look for, or empty for everything.</param>
/// <param name="Artist">Whose albums, or empty for everyone's.</param>
/// <param name="View">The order, and whether the albums get the names of their groups.</param>
public sealed record AlbumFilter(string Search, string Artist, PageView View)
{
    /// <summary>Gets a value indicating whether only albums saved to listen to later are shown.</summary>
    public bool IsListenLater { get; init; }

    /// <summary>Gets the order.</summary>
    public AlbumSortOrder Order => View.Order ?? AlbumSortOrder.Artist;
}
