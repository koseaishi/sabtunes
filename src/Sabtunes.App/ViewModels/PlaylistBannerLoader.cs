using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Finds the album covers for the picture above a playlist.
/// </summary>
public sealed class PlaylistBannerLoader(PlaylistCoverService covers, IThumbnailStore thumbnails)
{
    // Two more than the playlist's own cover has: the banner is larger, so smaller tiles can still be recognized.
    private const int MostCovers = 9;

    /// <summary>Finds the covers.</summary>
    /// <param name="contents">What the playlist holds.</param>
    /// <returns>The covers, the most important first; none when no album has one.</returns>
    public async Task<IReadOnlyList<BannerCover>> LoadAsync(PlaylistContents contents)
    {
        var albums = await covers.PickAlbumsAsync(contents, MostCovers);
        return albums
            .Select(key => new BannerCover(
                new ThumbnailReference(thumbnails.GetThumbnailPath(key)),
                contents.Entries.First(entry => entry.Track.AlbumKey == key).Track.Path))
            .ToList();
    }
}
