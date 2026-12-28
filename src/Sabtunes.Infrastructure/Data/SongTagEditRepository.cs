using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// SQLite storage for the tags the user gave songs or took from them.
/// </summary>
internal sealed class SongTagEditRepository(SqliteConnectionFactory connectionFactory) : ISongTagEditRepository
{
    private const string SelectSql = "SELECT path, tag, is_added FROM song_tag_edits;";

    private const string UpsertSql = """
        INSERT INTO song_tag_edits (path, tag, is_added) VALUES ($path, $tag, $added)
        ON CONFLICT (path, tag) DO UPDATE SET tag = excluded.tag, is_added = excluded.is_added;
        """;

    public IReadOnlyList<SongTagEdit> GetEdits()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectSql;
        using var reader = command.ExecuteReader();

        var edits = new List<SongTagEdit>();
        while (reader.Read())
        {
            edits.Add(new SongTagEdit(reader.GetString(0), reader.GetString(1), reader.GetBoolean(2)));
        }

        return edits;
    }

    public void Save(IReadOnlyCollection<SongTagEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);

        using var connection = connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpsertSql;
        var path = command.Parameters.Add("$path", SqliteType.Text);
        var tag = command.Parameters.Add("$tag", SqliteType.Text);
        var added = command.Parameters.Add("$added", SqliteType.Integer);
        foreach (var edit in edits)
        {
            path.Value = edit.Path;
            tag.Value = edit.Tag;
            added.Value = edit.IsAdded;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}
