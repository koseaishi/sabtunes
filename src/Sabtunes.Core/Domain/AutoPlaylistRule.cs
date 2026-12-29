namespace Sabtunes.Core.Domain;

/// <summary>
/// What an auto-playlist holds. Every condition that is set must hold; unset ones are ignored.
/// </summary>
public sealed record AutoPlaylistRule
{
    /// <summary>Gets only albums added in the last this many days, or <see langword="null"/> for any.</summary>
    public int? AddedWithinDays { get; init; }

    /// <summary>Gets the earliest release year, or <see langword="null"/> for any.</summary>
    public int? YearFrom { get; init; }

    /// <summary>Gets the latest release year, or <see langword="null"/> for any.</summary>
    public int? YearTo { get; init; }

    /// <summary>Gets text the artist or album artist must contain; empty for any.</summary>
    public string Artist { get; init; } = "";

    /// <summary>Gets genres, separated by commas, of which the song must have one; empty for any.</summary>
    public string Genre { get; init; } = "";

    /// <summary>Gets tags, separated by commas, all of which the song must have; empty for any.</summary>
    public string Tags { get; init; } = "";

    /// <summary>Gets the file formats of which the song must have one; <see cref="AudioFormats.None"/> for any.</summary>
    public AudioFormats Formats { get; init; }

    /// <summary>Gets the mood the songs must have.</summary>
    public SongMood Mood { get; init; } = SongMood.Any;

    /// <summary>Gets whether only liked songs count.</summary>
    public bool IsLikedOnly { get; init; }

    /// <summary>Gets the fewest stars a song must have; 0 for any, rated or not.</summary>
    public int LeastStars { get; init; }

    /// <summary>Gets which play history counts.</summary>
    public PlayHistoryFilter Plays { get; init; } = PlayHistoryFilter.Any;

    /// <summary>Gets, with <see cref="PlayHistoryFilter.NotRecently"/>, how long a song must have gone unplayed.</summary>
    public int NotPlayedForDays { get; init; } = 30;

    /// <summary>Gets the order of the songs.</summary>
    public AutoPlaylistOrder Order { get; init; } = AutoPlaylistOrder.RecentlyAdded;

    /// <summary>Gets the most songs to keep; 0 keeps them all.</summary>
    public int Limit { get; init; }
}
