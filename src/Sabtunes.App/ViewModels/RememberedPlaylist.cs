using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// How a playlist looked when it was last open, shown at once while it is read again.
/// </summary>
/// <param name="Contents">Its songs.</param>
/// <param name="BannerCovers">The covers above them.</param>
public sealed record RememberedPlaylist(PlaylistContents Contents, IReadOnlyList<BannerCover> BannerCovers);
