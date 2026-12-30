using System.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The open playlist as albums, when it is to be shown that way.
/// </summary>
public sealed partial class PlaylistAlbumsViewModel : ObservableObject
{
    private IReadOnlyList<PlaylistRowViewModel> _rows = [];

    [ObservableProperty]
    private bool _isShown;

    [ObservableProperty]
    private IReadOnlyList<PlaylistAlbumViewModel> _items = [];

    // Whether they are divided by letters, years or the like.
    [ObservableProperty]
    private bool _hasGroups;

    /// <summary>Puts songs in place of the albums that stand for them.</summary>
    /// <param name="selection">What a command was given: one item, or a list's selected items.</param>
    /// <returns>The same with song rows only.</returns>
    public static object? ToRows(object? selection) => selection switch
    {
        PlaylistAlbumViewModel album => album.Rows,
        IEnumerable items => items.Cast<object>().SelectMany<object, object>(item => item is PlaylistAlbumViewModel album ? album.Rows : [item]).ToList(),
        _ => selection,
    };

    /// <summary>Finds the playlist's songs from one album.</summary>
    /// <param name="item">The album, or any of its songs in the playlist.</param>
    /// <returns>The songs; none for anything that is not from the playlist.</returns>
    public IReadOnlyList<Track> FindSongs(object? item) => item switch
    {
        PlaylistAlbumViewModel album => album.Rows.Select(row => row.Track).ToList(),
        PlaylistRowViewModel song => _rows.Where(row => row.AlbumKey == song.AlbumKey).Select(row => row.Track).ToList(),
        _ => [],
    };

    /// <summary>Follows the playlist.</summary>
    /// <param name="rows">Its songs.</param>
    /// <param name="view">How it is shown.</param>
    public void Show(IReadOnlyList<PlaylistRowViewModel> rows, PageView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        _rows = rows;
        Items = view.ShowsAlbums ? Create(rows, view) : [];
        HasGroups = Items.Any(album => album.GroupName.Length > 0);
        IsShown = view.ShowsAlbums;
    }

    /// <summary>Shows the covers again after thumbnails changed.</summary>
    public void RefreshCovers()
    {
        foreach (var album in Items)
        {
            album.RefreshCover();
        }
    }

    // In the playlist's own order letters and years come up again and again, so there is nothing to divide by.
    private static List<PlaylistAlbumViewModel> Create(IReadOnlyList<PlaylistRowViewModel> rows, PageView view)
    {
        var albums = PlaylistOrder.FindAlbums(rows, row => row.Track, view.Order);
        var hasGroups = view.HasGroups(albums.Count);
        return albums
            .Select(album => new PlaylistAlbumViewModel(
                album.Summary, album.Songs, hasGroups && view.Order is { } order ? AlbumGroups.Of(album.Summary, order) : ""))
            .ToList();
    }
}
