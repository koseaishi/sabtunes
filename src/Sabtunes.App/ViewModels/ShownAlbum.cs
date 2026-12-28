namespace Sabtunes.App.ViewModels;

/// <summary>An album to scroll the grid to.</summary>
/// <param name="Album">The album.</param>
/// <param name="IsArriving">Whether the grid was not shown before, or with other albums.</param>
public sealed record ShownAlbum(AlbumTileViewModel Album, bool IsArriving);
