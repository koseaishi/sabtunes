using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// <see cref="IPlaylistRepository"/> and <see cref="IPlayStatsRepository"/> in the library database.
/// </summary>
internal sealed class PlaylistRepository : IPlaylistRepository, IPlayStatsRepository
{
    private const string SelectPlaylistsSql = "SELECT id, name, rule_json, picture_path FROM playlists ORDER BY sort_order, id;";

    private const string InsertPlaylistSql = """
        INSERT INTO playlists (name, sort_order, rule_json)
        VALUES ($name, (SELECT COALESCE(MAX(sort_order), 0) + 1 FROM playlists), $rule)
        RETURNING id;
        """;

    private const string UpdateOrderSql = "UPDATE playlists SET sort_order = $order WHERE id = $id;";

    private const string RenameSql = "UPDATE playlists SET name = $name WHERE id = $id;";

    private const string SetRuleSql = "UPDATE playlists SET rule_json = $rule WHERE id = $id;";

    private const string SetPictureSql = "UPDATE playlists SET picture_path = $path WHERE id = $id;";

    private const string DeletePlaylistSql = "DELETE FROM playlists WHERE id = $id;";

    private const string SelectEntriesSql = "SELECT path FROM playlist_entries WHERE playlist_id = $id ORDER BY position;";

    private const string DeleteEntriesSql = "DELETE FROM playlist_entries WHERE playlist_id = $id;";

    private const string InsertEntrySql = "INSERT INTO playlist_entries (playlist_id, position, path) VALUES ($id, $position, $path);";

    private const string SelectRemovedSql = "SELECT path FROM playlist_removed_songs WHERE playlist_id = $id;";

    private const string InsertRemovedSql = "INSERT OR IGNORE INTO playlist_removed_songs (playlist_id, path) VALUES ($id, $path);";

    private const string DeleteRemovedSql = "DELETE FROM playlist_removed_songs WHERE playlist_id = $id;";

    private const string RecordPlaySql = """
        INSERT INTO play_stats (path, play_count, last_played_ticks) VALUES ($path, 1, $ticks)
        ON CONFLICT (path) DO UPDATE SET play_count = play_count + 1, last_played_ticks = excluded.last_played_ticks;
        """;

    private const string SelectPlayStatsSql = "SELECT path, play_count, last_played_ticks FROM play_stats;";

    // Rules are stored as JSON with enum names, so the column stays readable and new fields need no migration.
    private static readonly JsonSerializerOptions RuleOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly SqliteConnectionFactory _connectionFactory;

    public PlaylistRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public IReadOnlyList<Playlist> GetPlaylists()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectPlaylistsSql;
        using var reader = command.ExecuteReader();

        var playlists = new List<Playlist>();
        while (reader.Read())
        {
            var rule = reader.IsDBNull(2) ? null : ReadRule(reader.GetString(2));
            playlists.Add(new Playlist(reader.GetInt64(0), reader.GetString(1), rule)
            {
                PicturePath = reader.IsDBNull(3) ? null : reader.GetString(3),
            });
        }

        return playlists;
    }

    public Playlist Create(string name, AutoPlaylistRule? rule)
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = InsertPlaylistSql;
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$rule", rule is null ? DBNull.Value : JsonSerializer.Serialize(rule, RuleOptions));
        var id = (long)command.ExecuteScalar()!;
        return new Playlist(id, name, rule);
    }

    public void Rename(long id, string name) =>
        Execute(RenameSql, ("$id", id), ("$name", name));

    public void SetRule(long id, AutoPlaylistRule rule) =>
        Execute(SetRuleSql, ("$id", id), ("$rule", JsonSerializer.Serialize(rule, RuleOptions)));

    public void SetPicture(long id, string? path) =>
        Execute(SetPictureSql, ("$id", id), ("$path", path ?? (object)DBNull.Value));

    public void SetOrder(IReadOnlyList<long> ids)
    {
        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpdateOrderSql;
        var order = command.Parameters.Add("$order", SqliteType.Integer);
        var id = command.Parameters.Add("$id", SqliteType.Integer);
        for (var i = 0; i < ids.Count; i++)
        {
            order.Value = i;
            id.Value = ids[i];
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    // Entries and removed songs go with it (ON DELETE CASCADE).
    public void Delete(long id) => Execute(DeletePlaylistSql, ("$id", id));

    public IReadOnlyList<string> GetEntryPaths(long id)
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectEntriesSql;
        command.Parameters.AddWithValue("$id", id);
        return ReadPaths(command);
    }

    public IReadOnlyList<string> GetRemovedPaths(long id)
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectRemovedSql;
        command.Parameters.AddWithValue("$id", id);
        return ReadPaths(command);
    }

    public void AddRemovedPath(long id, string path) => Execute(InsertRemovedSql, ("$id", id), ("$path", path));

    public void ClearRemovedPaths(long id) => Execute(DeleteRemovedSql, ("$id", id));

    public void SetEntryPaths(long id, IReadOnlyList<string> paths)
    {
        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();

        using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = DeleteEntriesSql;
            delete.Parameters.AddWithValue("$id", id);
            delete.ExecuteNonQuery();
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = InsertEntrySql;
            insert.Parameters.AddWithValue("$id", id);
            var position = insert.Parameters.Add("$position", SqliteType.Integer);
            var path = insert.Parameters.Add("$path", SqliteType.Text);
            for (var i = 0; i < paths.Count; i++)
            {
                position.Value = i;
                path.Value = paths[i];
                insert.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    public void RecordPlay(string path, DateTime playedUtc) =>
        Execute(
            RecordPlaySql,
            ("$path", path),
            ("$ticks", playedUtc.ToUniversalTime().Ticks));

    public IReadOnlyDictionary<string, TrackPlayStats> GetPlayStats()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectPlayStatsSql;
        using var reader = command.ExecuteReader();

        var stats = new Dictionary<string, TrackPlayStats>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            stats[reader.GetString(0)] = new TrackPlayStats(reader.GetInt32(1), new DateTime(reader.GetInt64(2), DateTimeKind.Utc));
        }

        return stats;
    }

    private static List<string> ReadPaths(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var paths = new List<string>();
        while (reader.Read())
        {
            paths.Add(reader.GetString(0));
        }

        return paths;
    }

    // A rule written by a newer version, or edited by hand into nonsense, falls back to "everything".
    private static AutoPlaylistRule ReadRule(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AutoPlaylistRule>(json, RuleOptions) ?? new AutoPlaylistRule();
        }
        catch (JsonException)
        {
            return new AutoPlaylistRule();
        }
    }

    [SuppressMessage("Security", "CA2100", Justification = "Every caller passes a constant; values are parameters.")]
    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }
}
