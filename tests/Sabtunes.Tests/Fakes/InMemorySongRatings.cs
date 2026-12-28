using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Fakes;

/// <summary>Ratings kept in memory.</summary>
internal sealed class InMemorySongRatings : ISongRatingRepository
{
    private readonly Dictionary<string, SongRating> _ratings = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, SongRating> GetRatings() =>
        new Dictionary<string, SongRating>(_ratings, StringComparer.OrdinalIgnoreCase);

    public void Save(IReadOnlyDictionary<string, SongRating> ratings)
    {
        foreach (var (path, rating) in ratings)
        {
            _ratings[path] = rating;
        }
    }
}
