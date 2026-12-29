using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One tile in the album grid. Small, and the album itself never changes: the grid may hold tens of thousands.
/// </summary>
public sealed partial class AlbumTileViewModel : ObservableObject
{
    // Whether the page marks it as played, as among the albums saved to listen to later. Set with each new album list.
    [ObservableProperty]
    private bool _isPlayed;

    public AlbumTileViewModel(AlbumSummary album, string thumbnailPath)
    {
        ArgumentNullException.ThrowIfNull(album);

        Album = album;
        AlbumId = album.Id;
        Title = album.Title.Length > 0 ? album.Title : Phrase.Of("Unknown album");
        Thumbnail = new ThumbnailReference(thumbnailPath);

        Artist = album.AlbumArtist.Length > 0 ? album.AlbumArtist : Phrase.Of("Unknown artist");
        YearSuffix = album.Year > 0 ? string.Create(CultureInfo.InvariantCulture, $" · {album.Year}") : "";
    }

    public AlbumSummary Album { get; }

    public long AlbumId { get; }

    public string Title { get; }

    public string Artist { get; }

    /// <summary>Gets what follows the artist: the year, when known.</summary>
    public string YearSuffix { get; }

    public ThumbnailReference Thumbnail { get; }

    /// <summary>
    /// Gets or sets the group header the tile shows under. Set by the main view model before each new album list
    /// is shown (the grid groups when the list arrives), so it needs no change notification.
    /// </summary>
    public string GroupName { get; set; } = "";
}
