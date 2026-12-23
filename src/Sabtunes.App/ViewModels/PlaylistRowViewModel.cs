using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One song in the open playlist.
/// </summary>
public sealed partial class PlaylistRowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isPlaying;

    public PlaylistRowViewModel(int number, int position, Track track, TrackPlayStats? stats)
    {
        ArgumentNullException.ThrowIfNull(track);

        Number = number.ToString(CultureInfo.InvariantCulture);
        Position = position;
        Track = track;
        Duration = TimeFormat.Format(track.Duration);
        Plays = stats is { PlayCount: > 0 } ? stats.PlayCount.ToString(CultureInfo.InvariantCulture) : "";
        PlaysTip = stats is null
            ? "Never played"
            : string.Create(CultureInfo.CurrentCulture, $"Played {stats.PlayCount} times, last on {stats.LastPlayedUtc.ToLocalTime():d}");
    }

    /// <summary>Gets the row number shown (1 = first).</summary>
    public string Number { get; }

    /// <summary>Gets the song's place in the playlist's stored entries (missing files keep their places).</summary>
    public int Position { get; }

    public Track Track { get; }

    /// <summary>Gets the entry this row shows, for edits that check it is still where it was.</summary>
    public PlaylistEntry Entry => new(Position, Track);

    public string Title => Track.Title;

    public string Artist => Track.Artist;

    public string Album => Track.Album;

    public string Duration { get; }

    /// <summary>Gets the play count, or empty when never played.</summary>
    public string Plays { get; }

    public string PlaysTip { get; }
}
