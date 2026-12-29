using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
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
            ? Phrase.Of("Never played")
            : Phrase.With(
                "{0}, last on {1:d}",
                Phrase.Count("Played {0:N0} time", "Played {0:N0} times", stats.PlayCount),
                stats.LastPlayedUtc.ToLocalTime());
    }

    /// <summary>Creates the rows of a playlist.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="contents">Its songs.</param>
    /// <param name="view">How its page is shown.</param>
    /// <param name="thumbnails">Finds their covers.</param>
    /// <returns>One row for each song, in order.</returns>
    public static IReadOnlyList<PlaylistRowViewModel> CreateAll(
        long playlistId, PlaylistContents contents, PageView view, IThumbnailStore thumbnails)
    {
        ArgumentNullException.ThrowIfNull(contents);

        var occurrences = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return PlaylistOrder.Arrange(contents.Entries, entry => entry.Track, view)
            .Select((entry, index) =>
            {
                var path = entry.Track.Path;
                var occurrence = occurrences.GetValueOrDefault(path);
                occurrences[path] = occurrence + 1;
                return new PlaylistRowViewModel(index + 1, entry, contents.Stats.GetValueOrDefault(path), thumbnails)
                {
                    Key = new PlaylistRowKey(playlistId, path, occurrence),
                };
            })
            .ToList();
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
