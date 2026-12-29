using System.Text.Json;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// SQLite storage for the songs of the albums saved to listen to later.
/// </summary>
internal sealed class ToListenRepository(SqliteConnectionFactory connectionFactory) : IToListenRepository
{
    private const string SelectSql = "SELECT path, is_played FROM songs_to_listen;";

    // Without the condition SQLite would read ON as part of a join.
    private const string SaveSql = """
        INSERT INTO songs_to_listen (path, is_played) SELECT value, 0 FROM json_each($paths) WHERE true
        ON CONFLICT (path) DO UPDATE SET is_played = 0;
        """;

    private const string MarkPlayedSql = "UPDATE songs_to_listen SET is_played = 1 WHERE path = $path AND is_played = 0;";

    private const string RemoveSql = "DELETE FROM songs_to_listen WHERE path IN (SELECT value FROM json_each($paths));";

    public IReadOnlyDictionary<string, bool> GetSongs()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectSql;
        using var reader = command.ExecuteReader();

        var songs = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            songs[reader.GetString(0)] = reader.GetBoolean(1);
        }

        return songs;
    }

    public void Save(IReadOnlyCollection<string> paths)
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SaveSql;
        command.Parameters.AddWithValue("$paths", JsonSerializer.Serialize(paths));
        command.ExecuteNonQuery();
    }

    public bool MarkPlayed(string path)
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = MarkPlayedSql;
        command.Parameters.AddWithValue("$path", path);
        return command.ExecuteNonQuery() > 0;
    }

    public void Remove(IReadOnlyCollection<string> paths)
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = RemoveSql;
        command.Parameters.AddWithValue("$paths", JsonSerializer.Serialize(paths));
        command.ExecuteNonQuery();
    }
}
