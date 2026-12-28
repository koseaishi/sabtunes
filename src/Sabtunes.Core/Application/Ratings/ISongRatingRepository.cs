using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Ratings;

/// <summary>
/// Stores ratings by file path, apart from the scanned tracks so rescans never lose them.
/// </summary>
/// <remarks>Blocks; call it off the UI thread.</remarks>
public interface ISongRatingRepository
{
    /// <summary>Gets every rating.</summary>
    /// <returns>The ratings by file path (case-insensitive).</returns>
    IReadOnlyDictionary<string, SongRating> GetRatings();

    /// <summary>Stores ratings in one transaction; <see cref="SongRating.None"/> removes one.</summary>
    /// <param name="ratings">The ratings by file path.</param>
    void Save(IReadOnlyDictionary<string, SongRating> ratings);
}
