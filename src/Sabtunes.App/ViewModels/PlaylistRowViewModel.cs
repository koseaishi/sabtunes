using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One song in the open playlist.
/// </summary>
public sealed partial class PlaylistRowViewModel : ObservableObject, IKeyedRow
{
    private readonly IThumbnailStore _thumbnails;

    [ObservableProperty]
    private bool _isPlaying;

    public PlaylistRowViewModel(int number, PlaylistEntry entry, TrackPlayStats? stats, IThumbnailStore thumbnails)
    {
        ArgumentNullException.ThrowIfNull(entry);

        Number = number.ToString(CultureInfo.InvariantCulture);
        _thumbnails = thumbnails;
        Entry = entry;
        Duration = TimeFormat.Format(entry.Track.Duration);
        Plays = stats is { PlayCount: > 0 } ? stats.PlayCount.ToString(CultureInfo.InvariantCulture) : "";
        PlaysTip = stats is null
            ? "Never played"
            : string.Create(CultureInfo.CurrentCulture, $"Played {stats.PlayCount} times, last on {stats.LastPlayedUtc.ToLocalTime():d}");
    }

    public required PlaylistRowKey Key { get; init; }

    /// <summary>Gets the row number shown (1 = first).</summary>
    public string Number { get; }

    /// <summary>Gets the song's place in the playlist's stored entries (missing files keep their places).</summary>
    public int Position => Entry.Position;

    public Track Track => Entry.Track;

    /// <summary>Gets the entry this row shows, for edits that check it is still where it was.</summary>
    public PlaylistEntry Entry { get; }

    public string Title => Track.Title;

    public string Artist => Track.Artist;

    public string Album => Track.Album;

    public string AlbumKey => Track.AlbumKey;

    public string Duration { get; }

    /// <summary>Gets the album's cover. A new reference each time, so a refreshed row loads its image again.</summary>
    public ThumbnailReference Thumbnail => new(_thumbnails.GetThumbnailPath(Track.AlbumKey));

    /// <summary>Gets the play count, or empty when never played.</summary>
    public string Plays { get; }

    public string PlaysTip { get; }

    /// <summary>Shows the cover again after thumbnails changed.</summary>
    public void RefreshCover() => OnPropertyChanged(nameof(Thumbnail));
}
