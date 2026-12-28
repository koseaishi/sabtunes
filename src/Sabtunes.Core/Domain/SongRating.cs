namespace Sabtunes.Core.Domain;

/// <summary>
/// What the user thinks of a song: a heart, stars, or both.
/// </summary>
/// <param name="LikedUtc">When it was liked, or <see langword="null"/> when it is not.</param>
/// <param name="Stars">The stars, 1 to <see cref="MostStars"/>; 0 when not rated.</param>
public sealed record SongRating(DateTime? LikedUtc, int Stars)
{
    /// <summary>The most stars a song can have.</summary>
    public const int MostStars = 5;

    /// <summary>Gets the rating of a song that has none.</summary>
    public static SongRating None { get; } = new(null, 0);

    /// <summary>Gets whether the song is liked.</summary>
    public bool IsLiked => LikedUtc is not null;
}
