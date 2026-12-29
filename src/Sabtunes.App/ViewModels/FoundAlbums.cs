namespace Sabtunes.App.ViewModels;

/// <summary>
/// Albums a page found for the grid.
/// </summary>
/// <param name="Albums">The albums, in order.</param>
/// <param name="IsNewPage">Whether the page opens with them, rather than having changed.</param>
public sealed record FoundAlbums(IReadOnlyList<AlbumTileViewModel> Albums, bool IsNewPage);
