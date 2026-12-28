using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Scrobbling;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// <see cref="IPendingScrobbles"/> in the library database.
/// </summary>
internal sealed class PendingScrobbleRepository : IPendingScrobbles
{
    private const string InsertSql = """
        INSERT INTO pending_scrobbles (artist, title, album, album_artist, track_number, duration_ms, started_ticks)
        VALUES ($artist, $title, $album, $album_artist, $track_number, $duration_ms, $started_ticks);
        """;

    private const string SelectOldestSql = """
        SELECT id, artist, title, album, album_artist, track_number, duration_ms, started_ticks
        FROM pending_scrobbles
        ORDER BY id
        LIMIT $limit;
        """;

    private const string DeleteSql = "DELETE FROM pending_scrobbles WHERE id IN (SELECT value FROM json_each($ids));";

    private const string ClearSql = "DELETE FROM pending_scrobbles;";

    private const string CountSql = "SELECT COUNT(*) FROM pending_scrobbles;";

    private readonly SqliteConnectionFactory _connectionFactory;

    public PendingScrobbleRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public void Add(Scrobble scrobble) => Execute(
        InsertSql,
        ("$artist", scrobble.Artist),
        ("$title", scrobble.Title),
        ("$album", scrobble.Album),
        ("$album_artist", scrobble.AlbumArtist),
        ("$track_number", scrobble.TrackNumber),
        ("$duration_ms", (long)scrobble.Duration.TotalMilliseconds),
        ("$started_ticks", scrobble.StartedUtc.Ticks));

    public IReadOnlyList<(long Id, Scrobble Scrobble)> GetOldest(int limit)
    {
        using var connection = _connectionFactory.Open();
        using var command = CreateCommand(connection, SelectOldestSql, ("$limit", limit));
        using var reader = command.ExecuteReader();

        var scrobbles = new List<(long Id, Scrobble Scrobble)>();
        while (reader.Read())
        {
            scrobbles.Add((reader.GetInt64(0), new Scrobble(
                Artist: reader.GetString(1),
                Title: reader.GetString(2),
                Album: reader.GetString(3),
                AlbumArtist: reader.GetString(4),
                TrackNumber: reader.GetInt32(5),
                Duration: TimeSpan.FromMilliseconds(reader.GetInt64(6)),
                StartedUtc: new DateTime(reader.GetInt64(7), DateTimeKind.Utc))));
        }

        return scrobbles;
    }

    public void Remove(IReadOnlyCollection<long> ids) => Execute(DeleteSql, ("$ids", JsonSerializer.Serialize(ids)));

    public void Clear() => Execute(ClearSql);

    public int Count()
    {
        using var connection = _connectionFactory.Open();
        using var command = CreateCommand(connection, CountSql);
        return (int)(long)(command.ExecuteScalar() ?? 0L);
    }

    [SuppressMessage("Security", "CA2100", Justification = "Every caller passes a constant; values are parameters.")]
    private static SqliteCommand CreateCommand(SqliteConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = _connectionFactory.Open();
        using var command = CreateCommand(connection, sql, parameters);
        command.ExecuteNonQuery();
    }
}
