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

    /// <summary>Put together anew every time the playlist opens: random, but varied, and with fewer songs played lately.</summary>
    Mix,

    /// <summary>Most stars first, then the liked ones.</summary>
    TopRated,

    /// <summary>Liked last first.</summary>
    RecentlyLiked,

    /// <summary>By file format, the lossless ones first, then by album artist, album and track order.</summary>
    Format,
}
