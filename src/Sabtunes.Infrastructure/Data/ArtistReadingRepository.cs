using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// SQLite storage for the readings of artists' names.
/// </summary>
internal sealed class ArtistReadingRepository(SqliteConnectionFactory connectionFactory) : IArtistReadingRepository
{
    private const string UpsertReadingSql = """
        INSERT INTO artist_readings (artist, reading) VALUES ($artist, $reading)
        ON CONFLICT (artist) DO UPDATE SET reading = excluded.reading;
        """;

    public void Save(IReadOnlyDictionary<string, string> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        using var connection = connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpsertReadingSql;
        var artist = command.Parameters.Add("$artist", SqliteType.Text);
        var reading = command.Parameters.Add("$reading", SqliteType.Text);
        foreach (var (name, kana) in readings)
        {
            artist.Value = name;
            reading.Value = kana;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}
