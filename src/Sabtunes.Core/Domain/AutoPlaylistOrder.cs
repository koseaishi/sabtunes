namespace Sabtunes.Core.Domain;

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
