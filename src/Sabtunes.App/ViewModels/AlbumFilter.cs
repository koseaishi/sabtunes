using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Which albums the grid shows, and how.
/// </summary>
/// <param name="Search">The words to find; blank finds everything.</param>
/// <param name="Artist">Whose albums, by the name shown on them; empty for everyone's.</param>
/// <param name="Order">The order.</param>
/// <param name="ShowGroups">Whether the albums are under group headers.</param>
public sealed record AlbumFilter(string Search, string Artist, AlbumSortOrder Order, bool ShowGroups);
