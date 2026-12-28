using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// SQLite storage for liked and rated songs.
/// </summary>
internal sealed class SongRatingRepository(SqliteConnectionFactory connectionFactory) : ISongRatingRepository
{
    private const string SelectSql = "SELECT path, liked_ticks, stars FROM song_ratings WHERE liked_ticks IS NOT NULL OR stars > 0;";

    private const string UpsertSql = """
        INSERT INTO song_ratings (path, liked_ticks, stars) VALUES ($path, $liked, $stars)
        ON CONFLICT (path) DO UPDATE SET liked_ticks = excluded.liked_ticks, stars = excluded.stars;
        """;

    public IReadOnlyDictionary<string, SongRating> GetRatings()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectSql;
        using var reader = command.ExecuteReader();

        var ratings = new Dictionary<string, SongRating>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            var liked = reader.IsDBNull(1) ? (DateTime?)null : new DateTime(reader.GetInt64(1), DateTimeKind.Utc);
            ratings[reader.GetString(0)] = new SongRating(liked, reader.GetInt32(2));
        }

        return ratings;
    }

    public void Save(IReadOnlyDictionary<string, SongRating> ratings)
    {
        ArgumentNullException.ThrowIfNull(ratings);

        using var connection = connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpsertSql;
        var path = command.Parameters.Add("$path", SqliteType.Text);
        var liked = command.Parameters.Add("$liked", SqliteType.Integer);
        var stars = command.Parameters.Add("$stars", SqliteType.Integer);
        foreach (var (file, rating) in ratings)
        {
            path.Value = file;
            liked.Value = rating.LikedUtc?.Ticks ?? (object)DBNull.Value;
            stars.Value = rating.Stars;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}
