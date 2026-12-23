using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One row in the selected album's track list.
/// </summary>
public sealed partial class TrackRowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isPlaying;

    // The search found this song (its title or artist), so the album panel points it out.
    [ObservableProperty]
    private bool _isSearchMatch;

    public TrackRowViewModel(Track track, int index, bool showDisc)
    {
        ArgumentNullException.ThrowIfNull(track);

        Track = track;
        Index = index;
        Number = track.TrackNumber <= 0
            ? ""
            : showDisc && track.DiscNumber > 0
                ? string.Create(CultureInfo.InvariantCulture, $"{track.DiscNumber}.{track.TrackNumber:00}")
                : track.TrackNumber.ToString(CultureInfo.InvariantCulture);
        Title = track.Title;

        // Only worth a second line on compilations and guest appearances.
        Artist = string.Equals(track.Artist, track.AlbumArtist, StringComparison.OrdinalIgnoreCase) ? "" : track.Artist;
        Duration = TimeFormat.Format(track.Duration);
    }

    public Track Track { get; }

    /// <summary>Gets the row's position in the album's track list.</summary>
    public int Index { get; }

    public string Number { get; }

    public string Title { get; }

    public string Artist { get; }

    public bool HasArtist => Artist.Length > 0;

    public string Duration { get; }
}
