using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Turns what the user picked or dragged (albums, song rows, queue rows, playlists and their rows) into songs.
/// </summary>
public sealed class TrackResolver
{
    private readonly ILibraryRepository _repository;
    private readonly PlaylistService _playlists;
    private readonly PageViewService _views;

    public TrackResolver(ILibraryRepository repository, PlaylistService playlists, PageViewService views)
    {
        _repository = repository;
        _playlists = playlists;
        _views = views;
    }

    /// <summary>Gets the songs of the items, in their order; an album or a playlist gives all its songs.</summary>
    /// <param name="items">The view models.</param>
    /// <returns>The songs.</returns>
    public Task<IReadOnlyList<Track>> ResolveAsync(IEnumerable<object> items) => ResolveAsync(items, _ => new PageView());

    /// <summary>Gets the songs of the items to play them: a playlist gives its songs in the order its page shows them.</summary>
    /// <param name="items">The view models.</param>
    /// <returns>The songs.</returns>
    public Task<IReadOnlyList<Track>> ResolveToPlayAsync(IEnumerable<object> items) =>
        ResolveAsync(items, playlist => _views.Get(PageKeys.Playlist(playlist.Id)));

    private async Task<IReadOnlyList<Track>> ResolveAsync(IEnumerable<object> items, Func<Playlist, PageView> viewOf)
    {
        ArgumentNullException.ThrowIfNull(items);

        var tracks = new List<Track>();
        foreach (var item in items)
        {
            switch (item)
            {
                case TrackRowViewModel row:
                    tracks.Add(row.Track);
                    break;
                case QueueRowViewModel row:
                    tracks.Add(row.Item.Track);
                    break;
                case PlaylistRowViewModel row:
                    tracks.Add(row.Track);
                    break;
                case PlaylistAlbumViewModel album:
                    tracks.AddRange(album.Rows.Select(row => row.Track));
                    break;
                case PlaylistItemViewModel playlist:
                    var contents = await _playlists.GetContentsAsync(playlist.Playlist);
                    var songs = contents.Entries.Select(entry => entry.Track).ToList();
                    tracks.AddRange(PlaylistOrder.Arrange(songs, song => song, viewOf(playlist.Playlist)));
                    break;
                case AlbumTileViewModel album:
                    var albumId = album.AlbumId;
                    tracks.AddRange(await Task.Run(() => _repository.GetAlbumTracks(albumId)));
                    break;
            }
        }

        return tracks;
    }
}
