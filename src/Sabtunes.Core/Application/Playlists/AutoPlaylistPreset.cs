using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// A ready-made auto-playlist.
/// </summary>
/// <param name="English">The name it starts with.</param>
/// <param name="Rule">Its rule.</param>
public sealed record AutoPlaylistPreset(string English, AutoPlaylistRule Rule)
{
    private const int MixLength = 30;
    private const int GoodStars = 4;

    /// <summary>Gets the songs the user liked, the latest first.</summary>
    public static AutoPlaylistPreset LikedSongs { get; } =
        new("Liked songs", new AutoPlaylistRule { IsLikedOnly = true, Order = AutoPlaylistOrder.RecentlyLiked });

    /// <summary>Gets what a new auto-playlist starts with, which shows songs right away.</summary>
    public static AutoPlaylistPreset SurpriseMix { get; } = Mix("Surprise mix", SongMood.Any);

    /// <summary>Gets all of them, in the order they are offered.</summary>
    public static IReadOnlyList<AutoPlaylistPreset> All { get; } =
    [
        LikedSongs,
        new("Top rated", new AutoPlaylistRule { LeastStars = GoodStars, Order = AutoPlaylistOrder.TopRated }),
        SurpriseMix,
        Mix("Energetic mix", SongMood.Energetic),
        Mix("Happy mix", SongMood.Happy),
        Mix("Chill mix", SongMood.Chill),
        Mix("Melancholic mix", SongMood.Melancholic),
        Mix("Dreamy mix", SongMood.Dreamy),
        Mix("Dark mix", SongMood.Dark),
    ];

    /// <summary>Gets what the playlist is called at first.</summary>
    public string Name => Phrase.Of(English);

    private static AutoPlaylistPreset Mix(string name, SongMood mood) =>
        new(name, new AutoPlaylistRule { Mood = mood, Order = AutoPlaylistOrder.Mix, Limit = MixLength });
}
