using System.Globalization;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One tile in the album grid. Immutable and small: the grid may hold tens of thousands.
/// </summary>
public sealed class AlbumTileViewModel
{
    private const string UnknownAlbumTitle = "Unknown album";
    private const string UnknownArtistName = "Unknown artist";

    public AlbumTileViewModel(AlbumSummary album, string thumbnailPath)
    {
        ArgumentNullException.ThrowIfNull(album);

        Album = album;
        AlbumId = album.Id;
        Title = album.Title.Length > 0 ? album.Title : UnknownAlbumTitle;
        Thumbnail = new ThumbnailReference(thumbnailPath);

        Artist = album.AlbumArtist.Length > 0 ? album.AlbumArtist : UnknownArtistName;
        Subtitle = album.Year > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{Artist} · {album.Year}")
            : Artist;
    }

    public AlbumSummary Album { get; }

    public long AlbumId { get; }

    public string Title { get; }

    public string Artist { get; }

    /// <summary>The artist and, when known, the year.</summary>
    public string Subtitle { get; }

    public ThumbnailReference Thumbnail { get; }

    /// <summary>
    /// Gets or sets the group header the tile shows under. Set by the main view model before each new album list
    /// is shown (the grid groups when the list arrives), so it needs no change notification.
    /// </summary>
    public string GroupName { get; set; } = "";
}
