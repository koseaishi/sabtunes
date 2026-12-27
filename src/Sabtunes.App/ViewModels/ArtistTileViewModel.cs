namespace Sabtunes.App.ViewModels;

/// <summary>
/// One tile in the artist grid.
/// </summary>
/// <param name="Name">The artist, as shown on their albums.</param>
/// <param name="AlbumCount">How many albums of theirs there are, in words.</param>
/// <param name="Thumbnail">The cover of their newest album.</param>
/// <param name="GroupName">The group header the tile shows under.</param>
public sealed record ArtistTileViewModel(string Name, string AlbumCount, ThumbnailReference Thumbnail, string GroupName);
