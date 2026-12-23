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

    /// <summary>Gets text the genre must contain; empty for any.</summary>
    public string Genre { get; init; } = "";

    /// <summary>Gets which play history counts.</summary>
    public PlayHistoryFilter Plays { get; init; } = PlayHistoryFilter.Any;

    /// <summary>Gets, with <see cref="PlayHistoryFilter.NotRecently"/>, how long a song must have gone unplayed.</summary>
    public int NotPlayedForDays { get; init; } = 30;

    /// <summary>Gets the order of the songs.</summary>
    public AutoPlaylistOrder Order { get; init; } = AutoPlaylistOrder.RecentlyAdded;

    /// <summary>Gets the most songs to keep; 0 keeps them all.</summary>
    public int Limit { get; init; }
}

/// <summary>
/// Which songs an auto-playlist takes by how they have been played.
/// </summary>
public enum PlayHistoryFilter
{
    /// <summary>Any song.</summary>
    Any,

    /// <summary>Songs never played.</summary>
    NeverPlayed,

    /// <summary>Songs played at least once.</summary>
    Played,

    /// <summary>Songs not played for a while (never played counts too).</summary>
    NotRecently,
}

/// <summary>
/// How an auto-playlist orders its songs.
/// </summary>
public enum AutoPlaylistOrder
{
    /// <summary>Newest additions first, each album in track order.</summary>
    RecentlyAdded,

    /// <summary>Most played first.</summary>
    MostPlayed,

    /// <summary>Last played first.</summary>
    RecentlyPlayed,

    /// <summary>By album artist, then album and track order.</summary>
    Artist,

    /// <summary>Shuffled anew every time the playlist opens.</summary>
    Random,
}
