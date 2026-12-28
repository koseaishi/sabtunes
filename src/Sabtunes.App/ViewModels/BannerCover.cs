namespace Sabtunes.App.ViewModels;

/// <summary>
/// One album cover in the picture above a playlist.
/// </summary>
/// <param name="Thumbnail">The small cover.</param>
/// <param name="TrackPath">A song of the album, to read the full cover from.</param>
public sealed record BannerCover(ThumbnailReference Thumbnail, string TrackPath);
