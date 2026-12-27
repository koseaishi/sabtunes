using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Every album in the library, as tiles, and finding some of them.
/// </summary>
public sealed class AlbumCatalog(ILibraryRepository repository, IThumbnailStore thumbnails)
{
    private AlbumSearchIndex _searchIndex = AlbumSearchIndex.Empty;
    private int _findVersion;

    /// <summary>Gets every album.</summary>
    public IReadOnlyList<AlbumTileViewModel> All { get; private set; } = [];

    /// <summary>Reads the albums from the library.</summary>
    /// <returns>A task that completes once they are read.</returns>
    public async Task LoadAsync() => (All, _searchIndex) = await Task.Run(() =>
    {
        var albums = repository.GetAlbums();
        var tiles = albums.Select(album => new AlbumTileViewModel(album, thumbnails.GetThumbnailPath(album.Key))).ToList();
        return ((IReadOnlyList<AlbumTileViewModel>)tiles, AlbumSearchIndex.Build(albums, repository.GetAlbumTrackText()));
    });

    /// <summary>Finds albums, and gives them the names of their groups.</summary>
    /// <param name="filter">Which albums.</param>
    /// <returns>The albums in order, or <see langword="null"/> when others were asked for in the meantime.</returns>
    public async Task<IReadOnlyList<AlbumTileViewModel>?> FindAsync(AlbumFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var version = ++_findVersion;
        var all = All;
        var index = _searchIndex;
        var now = DateTime.Now;
        var (tiles, groups) = await Task.Run(() =>
        {
            var candidates = filter.Artist.Length > 0 ? FindByArtist(all, filter.Artist) : all;
            var sorted = AlbumQuery.Apply(candidates, tile => tile.Album, filter.Search, filter.Order, index);
            var names = sorted.Select(tile => filter.ShowGroups ? AlbumGroups.Of(tile.Album, filter.Order, now) : "").ToArray();
            return (sorted, names);
        });
        if (version != _findVersion)
        {
            return null;
        }

        // Tiles are shared between lists, so group names are only written for the list actually shown.
        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].GroupName = groups[i];
        }

        return tiles;
    }

    // Someone without albums of their own, such as a guest, has those with songs of theirs.
    private List<AlbumTileViewModel> FindByArtist(IReadOnlyList<AlbumTileViewModel> albums, string artist)
    {
        var own = albums.Where(album => string.Equals(album.Artist, artist, StringComparison.OrdinalIgnoreCase)).ToList();
        if (own.Count > 0)
        {
            return own;
        }

        var appearances = repository.GetAlbumIdsWithSongsBy(artist).ToHashSet();
        return albums.Where(album => appearances.Contains(album.AlbumId)).ToList();
    }
}
