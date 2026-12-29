using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One album in a playlist that shows albums. It stands for the playlist's songs from it, not for the whole album.
/// </summary>
public sealed class PlaylistAlbumViewModel : ObservableObject
{
    public PlaylistAlbumViewModel(AlbumSummary album, IReadOnlyList<PlaylistRowViewModel> rows, string groupName)
    {
        ArgumentNullException.ThrowIfNull(album);

        Key = album.Key;
        Title = album.Title.Length > 0 ? album.Title : Phrase.Of("Unknown album");
        Artist = album.AlbumArtist;
        Rows = rows;
        GroupName = groupName;
        var count = Phrase.Count("{0:N0} song", "{0:N0} songs", rows.Count);
        SongCount = Artist.Length > 0 ? " · " + count : count;
    }

    public string Key { get; }

    public string Title { get; }

    public string Artist { get; }

    /// <summary>Gets what follows the artist: how many of the album's songs the playlist has.</summary>
    public string SongCount { get; }

    /// <summary>Gets the playlist's songs from this album.</summary>
    public IReadOnlyList<PlaylistRowViewModel> Rows { get; }

    /// <summary>Gets the header the album shows under; empty for none.</summary>
    public string GroupName { get; }

    /// <summary>Gets the cover. A new reference each time, so a refreshed tile loads its image again.</summary>
    public ThumbnailReference Thumbnail => Rows[0].Thumbnail;

    /// <summary>Shows the cover again after thumbnails changed.</summary>
    public void RefreshCover() => OnPropertyChanged(nameof(Thumbnail));
}
