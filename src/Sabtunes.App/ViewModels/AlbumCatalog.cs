using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Every album in the library, as tiles, and finding some of them.
/// </summary>
public sealed partial class AlbumCatalog
{
    private readonly ILibraryRepository _repository;
    private readonly IThumbnailStore _thumbnails;
    private readonly ArtistReadingService _readings;
    private readonly ToListenService _toListen;
    private readonly ILogger<AlbumCatalog> _logger;
    private AlbumSearchIndex _searchIndex = AlbumSearchIndex.Empty;
    private int _findVersion;
    private int _findArtistsVersion;

    public AlbumCatalog(
        ILibraryRepository repository,
        IThumbnailStore thumbnails,
        ArtistReadingService readings,
        ToListenService toListen,
        ILogger<AlbumCatalog> logger)
    {
        _repository = repository;
        _thumbnails = thumbnails;
        _readings = readings;
        _toListen = toListen;
        _logger = logger;
    }

    /// <summary>Raised when the albums were read again.</summary>
    public event EventHandler? Loaded;

    /// <summary>Gets every album.</summary>
    public IReadOnlyList<AlbumTileViewModel> All { get; private set; } = [];

    /// <summary>Gets the formats of all songs.</summary>
    public AudioFormats Formats { get; private set; }

    /// <summary>Reads the albums from the library.</summary>
    /// <returns>A task that completes once they are read.</returns>
    public async Task LoadAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        (All, _searchIndex) = await Task.Run(Read);
        Formats = All.Aggregate(AudioFormats.None, (formats, tile) => formats | tile.Album.Formats);
        LogLoaded(All.Count, stopwatch.ElapsedMilliseconds);
        Loaded?.Invoke(this, EventArgs.Empty);
    }

    private (IReadOnlyList<AlbumTileViewModel> Tiles, AlbumSearchIndex Index) Read()
    {
        var albums = _repository.GetAlbums();
        var tiles = albums.Select(album => new AlbumTileViewModel(album, _thumbnails.GetThumbnailPath(album.Key))).ToList();
        return (tiles, AlbumSearchIndex.Build(albums, _repository.GetAlbumTrackText()));
    }

    /// <summary>Finds out how kanji names are read that are new. They are sorted by it after the next load.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether there are new readings.</returns>
    public Task<bool> ReadArtistNamesAsync(CancellationToken cancellationToken)
    {
        var albums = All.Select(tile => tile.Album).ToList();
        return Task.Run(() => _readings.ReadNewAsync(albums, cancellationToken), cancellationToken);
    }

    /// <summary>Finds one album.</summary>
    /// <param name="albumKey">Its key.</param>
    /// <returns>The album, or <see langword="null"/> when it is not in the library.</returns>
    public AlbumTileViewModel? Find(string? albumKey) =>
        All.FirstOrDefault(tile => string.Equals(tile.Album.Key, albumKey, StringComparison.Ordinal));

    /// <summary>Tells whether an artist is in the library, with albums or only songs.</summary>
    /// <param name="artist">The artist.</param>
    /// <returns><see langword="false"/> when none of their songs are there.</returns>
    public Task<bool> HasArtistAsync(string artist)
    {
        var all = All;
        return Task.Run(() => FindByArtist(all, artist).Count > 0);
    }

    /// <summary>Finds albums, and gives them the names of their groups.</summary>
    /// <param name="filter">Which albums.</param>
    /// <returns>The albums in order, or <see langword="null"/> when others were asked for in the meantime.</returns>
    public async Task<IReadOnlyList<AlbumTileViewModel>?> FindAsync(AlbumFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var version = ++_findVersion;
        var saved = filter.IsListenLater ? await _toListen.GetAlbumsAsync() : null;
        var all = saved is null ? All : All.Where(tile => saved.ContainsKey(tile.Album.Key)).ToList();
        var index = _searchIndex;
        var (tiles, groups) = await Task.Run(() =>
        {
            var candidates = filter.Artist.Length > 0 ? FindByArtist(all, filter.Artist) : all;
            var sorted = AlbumQuery.Apply(candidates.Where(filter.HasFormat), tile => tile.Album, filter.Search, filter.Order, index);
            var hasGroups = filter.View.HasGroups(sorted.Count);
            var names = sorted.Select(tile => hasGroups ? AlbumGroups.Of(tile.Album, filter.Order) : "").ToArray();
            return (sorted, names);
        });
        if (version != _findVersion)
        {
            return null;
        }

        // Tiles are shared between lists, so group names and marks are only written for the list actually shown.
        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].GroupName = groups[i];
            tiles[i].IsPlayed = saved is not null && saved[tiles[i].Album.Key];
        }

        return tiles;
    }

    /// <summary>Finds an artist's own albums at once, so that a page can open with them already in it. Searches still
    /// running are given up.</summary>
    /// <param name="filter">Whose albums, and the order.</param>
    /// <returns>The albums in order; empty for someone who only has songs on others' albums,
    /// or none in the formats that are shown.</returns>
    public IReadOnlyList<AlbumTileViewModel> FindOwnAlbums(AlbumFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        _findVersion++;
        var tiles = AlbumQuery.Apply(OwnAlbums(All, filter.Artist).Where(filter.HasFormat), tile => tile.Album, "", filter.Order);
        var hasGroups = filter.View.HasGroups(tiles.Count);
        foreach (var tile in tiles)
        {
            tile.GroupName = hasGroups ? AlbumGroups.Of(tile.Album, filter.Order) : "";
            tile.IsPlayed = false;
        }

        return tiles;
    }

    /// <summary>Finds the artists that have albums among those a filter finds.</summary>
    /// <param name="filter">Which albums. Sorted by year, it orders the artists by how many albums they have.</param>
    /// <returns>The artists in order, or <see langword="null"/> when others were asked for in the meantime.</returns>
    public async Task<IReadOnlyList<ArtistTileViewModel>?> FindArtistsAsync(AlbumFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var version = ++_findArtistsVersion;
        var all = All;
        var index = _searchIndex;
        var artists = await Task.Run(() => FindArtists(all, filter, index));
        return version == _findArtistsVersion ? artists : null;
    }

    private static List<ArtistTileViewModel> FindArtists(IReadOnlyList<AlbumTileViewModel> all, AlbumFilter filter, AlbumSearchIndex index)
    {
        var order = filter.View.ArtistOrder;
        var isByName = order is AlbumSortOrder.Artist or AlbumSortOrder.ArtistDescending;
        var nameOrder = isByName ? order : AlbumSortOrder.Artist;
        var shown = all.Where(filter.HasFormat).ToList();
        var albumsByArtist = shown.ToLookup(tile => tile.Artist, StringComparer.OrdinalIgnoreCase);
        var found = AlbumQuery.Apply(shown, tile => tile.Album, filter.Search, nameOrder, index)
            .Select(tile => tile.Artist)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => albumsByArtist[name].ToList())
            .ToList();
        var hasGroups = filter.View.HasGroups(found.Count);
        IEnumerable<List<AlbumTileViewModel>> ordered = order switch
        {
            AlbumSortOrder.YearOldest => found.OrderBy(albums => albums.Count),
            AlbumSortOrder.YearNewest => found.OrderByDescending(albums => albums.Count),
            _ => found,
        };
        return ordered.Select(albums => CreateArtist(albums, isByName, hasGroups)).ToList();
    }

    private static ArtistTileViewModel CreateArtist(List<AlbumTileViewModel> albums, bool isByName, bool showGroups)
    {
        var newest = albums.OrderByDescending(tile => tile.Album.Year).First();
        var count = LibraryStatus.CountAlbums(albums.Count);
        var group = isByName ? AlbumGroups.Of(newest.Album, AlbumSortOrder.Artist) : count;
        return new ArtistTileViewModel(newest.Artist, count, newest.Thumbnail, showGroups ? group : "");
    }

    // Someone without albums of their own, such as a guest, has those with songs of theirs.
    private List<AlbumTileViewModel> FindByArtist(IReadOnlyList<AlbumTileViewModel> albums, string artist)
    {
        var own = OwnAlbums(albums, artist);
        if (own.Count > 0)
        {
            return own;
        }

        var appearances = _repository.GetAlbumIdsWithSongsBy(artist).ToHashSet();
        return albums.Where(album => appearances.Contains(album.AlbumId)).ToList();
    }

    private static List<AlbumTileViewModel> OwnAlbums(IReadOnlyList<AlbumTileViewModel> albums, string artist) =>
        albums.Where(album => string.Equals(album.Artist, artist, StringComparison.OrdinalIgnoreCase)).ToList();

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {AlbumCount} albums in {ElapsedMs} ms")]
    private partial void LogLoaded(int albumCount, long elapsedMs);
}
