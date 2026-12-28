using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// SQLite storage for what songs sound like.
/// </summary>
internal sealed class SongSoundRepository(SqliteConnectionFactory connectionFactory) : ISongSoundRepository
{
    private const string SelectSoundsSql =
        "SELECT path, loudness, brightness, pulse, major FROM song_sounds WHERE loudness IS NOT NULL;";

    private const string SelectTagScoresSql = "SELECT path, tag_scores FROM song_sounds WHERE length(tag_scores) > 0;";

    private const string SelectUnmeasuredSql = """
        SELECT tracks.path, tracks.size, tracks.modified_ticks
        FROM tracks
        LEFT JOIN song_sounds AS sounds
            ON sounds.path = tracks.path AND sounds.size = tracks.size AND sounds.modified_ticks = tracks.modified_ticks
        WHERE sounds.path IS NULL;
        """;

    private const string SelectUntaggedSql = """
        SELECT tracks.path, tracks.size, tracks.modified_ticks
        FROM tracks
        LEFT JOIN song_sounds AS sounds
            ON sounds.path = tracks.path AND sounds.size = tracks.size AND sounds.modified_ticks = tracks.modified_ticks
        WHERE sounds.tag_scores IS NULL;
        """;

    private const string UpsertSql = """
        INSERT INTO song_sounds (path, size, modified_ticks, loudness, brightness, pulse, major, tag_scores)
        VALUES ($path, $size, $modified, $loudness, $brightness, $pulse, $major, $scores)
        ON CONFLICT (path) DO UPDATE SET
            size = excluded.size, modified_ticks = excluded.modified_ticks, loudness = excluded.loudness,
            brightness = excluded.brightness, pulse = excluded.pulse, major = excluded.major,
            tag_scores = excluded.tag_scores;
        """;

    public IReadOnlyDictionary<string, SongSound> GetSounds()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectSoundsSql;
        using var reader = command.ExecuteReader();

        var sounds = new Dictionary<string, SongSound>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            sounds[reader.GetString(0)] =
                new SongSound(reader.GetDouble(1), reader.GetDouble(2), reader.GetDouble(3), reader.GetDouble(4));
        }

        return sounds;
    }

    public IReadOnlyDictionary<string, Half[]> GetTagScores()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectTagScoresSql;
        using var reader = command.ExecuteReader();

        var scores = new Dictionary<string, Half[]>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            scores[reader.GetString(0)] = MemoryMarshal.Cast<byte, Half>(reader.GetFieldValue<byte[]>(1)).ToArray();
        }

        return scores;
    }

    public IReadOnlyList<SongFile> GetUnmeasured()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectUnmeasuredSql;
        return ReadFiles(command);
    }

    public IReadOnlyList<SongFile> GetUntagged()
    {
        using var connection = connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectUntaggedSql;
        return ReadFiles(command);
    }

    public void Save(IReadOnlyCollection<MeasuredSong> songs)
    {
        ArgumentNullException.ThrowIfNull(songs);

        using var connection = connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpsertSql;
        var path = command.Parameters.Add("$path", SqliteType.Text);
        var size = command.Parameters.Add("$size", SqliteType.Integer);
        var modified = command.Parameters.Add("$modified", SqliteType.Integer);
        var loudness = command.Parameters.Add("$loudness", SqliteType.Real);
        var brightness = command.Parameters.Add("$brightness", SqliteType.Real);
        var pulse = command.Parameters.Add("$pulse", SqliteType.Real);
        var major = command.Parameters.Add("$major", SqliteType.Real);
        var scores = command.Parameters.Add("$scores", SqliteType.Blob);
        foreach (var (file, sound, tagScores) in songs)
        {
            path.Value = file.Path;
            size.Value = file.Stamp.SizeBytes;
            modified.Value = file.Stamp.ModifiedUtc.Ticks;
            loudness.Value = sound?.Loudness ?? (object)DBNull.Value;
            brightness.Value = sound?.Brightness ?? (object)DBNull.Value;
            pulse.Value = sound?.Pulse ?? (object)DBNull.Value;
            major.Value = sound?.Major ?? (object)DBNull.Value;
            scores.Value = tagScores is null ? DBNull.Value : ToBytes(tagScores);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static List<SongFile> ReadFiles(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var files = new List<SongFile>();
        while (reader.Read())
        {
            files.Add(new SongFile(
                reader.GetString(0), new FileStamp(reader.GetInt64(1), new DateTime(reader.GetInt64(2), DateTimeKind.Utc))));
        }

        return files;
    }

    private static byte[] ToBytes(IEnumerable<float> scores) =>
        MemoryMarshal.AsBytes(scores.Select(score => (Half)score).ToArray().AsSpan()).ToArray();
}
