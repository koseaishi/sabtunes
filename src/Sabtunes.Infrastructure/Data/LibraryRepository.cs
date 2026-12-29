using System.Text.Json;
using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// SQLite storage for tracks and the precomputed albums table.
/// </summary>
internal sealed partial class LibraryRepository : ILibraryRepository
{
    private readonly SqliteConnectionFactory _connectionFactory;

    public LibraryRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public void Initialize()
    {
        using var connection = _connectionFactory.Open();
        DatabaseMigrator.Migrate(connection);
    }

    public IReadOnlyDictionary<string, FileStamp> GetFileStamps()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectFileStampsSql;
        using var reader = command.ExecuteReader();

        var stamps = new Dictionary<string, FileStamp>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            stamps[reader.GetString(0)] = new FileStamp(reader.GetInt64(1), FromTicks(reader.GetInt64(2)));
        }

        return stamps;
    }

    public void UpsertTracks(IReadOnlyCollection<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        if (tracks.Count == 0)
        {
            return;
        }

        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = CreateUpsertTrackCommand(connection, transaction);

        foreach (var track in tracks)
        {
            BindTrack(command, track);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void RemoveTracks(IReadOnlyCollection<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0)
        {
            return;
        }

        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = DeleteTrackSql;
        var pathParameter = command.Parameters.Add("$path", SqliteType.Text);

        foreach (var path in paths)
        {
            pathParameter.Value = path;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void RebuildAlbums(DateTime nowUtc)
    {
        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = RebuildAlbumsSql;
        command.Parameters.AddWithValue("$now_ticks", nowUtc.Ticks);
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public IReadOnlyList<AlbumSummary> GetAlbums()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAlbumsSql;
        using var reader = command.ExecuteReader();

        var albums = new List<AlbumSummary>();
        while (reader.Read())
        {
            albums.Add(new AlbumSummary(
                Id: reader.GetInt64(0),
                Key: reader.GetString(1),
                AlbumArtist: reader.GetString(2),
                Title: reader.GetString(3),
                Year: reader.GetInt32(4),
                TrackCount: reader.GetInt32(5),
                DateAddedTicks: reader.GetInt64(6))
            {
                ArtistReading = reader.IsDBNull(7) ? null : reader.GetString(7),
                Formats = (AudioFormats)reader.GetInt32(8),
            });
        }

        return albums;
    }

    public IReadOnlyList<Track> GetAllTracks()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAllTracksSql;
        using var reader = command.ExecuteReader();

        var tracks = new List<Track>();
        while (reader.Read())
        {
            tracks.Add(ReadTrack(reader));
        }

        return tracks;
    }

    public IReadOnlyDictionary<long, string> GetAlbumTrackText()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAlbumTrackTextSql;
        using var reader = command.ExecuteReader();

        var text = new Dictionary<long, string>();
        while (reader.Read())
        {
            text[reader.GetInt64(0)] = reader.IsDBNull(1) ? "" : reader.GetString(1);
        }

        return text;
    }

    public IReadOnlyList<long> GetAlbumIdsWithSongsBy(string artist)
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAlbumIdsByTrackArtistSql;
        command.Parameters.AddWithValue("$artist", artist);
        using var reader = command.ExecuteReader();

        var ids = new List<long>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt64(0));
        }

        return ids;
    }

    public IReadOnlyList<Track> GetAlbumTracks(long albumId)
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAlbumTracksSql;
        command.Parameters.AddWithValue("$album_id", albumId);
        using var reader = command.ExecuteReader();

        var tracks = new List<Track>();
        while (reader.Read())
        {
            tracks.Add(ReadTrack(reader));
        }

        return tracks;
    }

    public IReadOnlyList<Track> GetTracksByPath(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0)
        {
            return [];
        }

        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectTracksByPathSql;
        command.Parameters.AddWithValue("$paths", JsonSerializer.Serialize(paths));
        using var reader = command.ExecuteReader();

        var found = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            var track = ReadTrack(reader);
            found[track.Path] = track;
        }

        return paths.Select(path => found.GetValueOrDefault(path)).OfType<Track>().ToList();
    }

    public IReadOnlyList<AlbumArtworkSource> GetAlbumsNeedingArtwork()
    {
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAlbumsNeedingArtworkSql;
        using var reader = command.ExecuteReader();

        var albums = new List<AlbumArtworkSource>();
        while (reader.Read())
        {
            albums.Add(new AlbumArtworkSource(
                AlbumId: reader.GetInt64(0),
                AlbumKey: reader.GetString(1),
                CoverTrackPath: reader.GetString(2),
                SourceModifiedUtc: FromTicks(reader.GetInt64(3))));
        }

        return albums;
    }

    public void MarkArtworkChecked(IReadOnlyCollection<AlbumArtworkSource> albums)
    {
        ArgumentNullException.ThrowIfNull(albums);
        if (albums.Count == 0)
        {
            return;
        }

        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = MarkArtworkCheckedSql;
        var ticksParameter = command.Parameters.Add("$ticks", SqliteType.Integer);
        var idParameter = command.Parameters.Add("$id", SqliteType.Integer);

        foreach (var album in albums)
        {
            ticksParameter.Value = album.SourceModifiedUtc.Ticks;
            idParameter.Value = album.AlbumId;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void ResetArtworkChecked(IReadOnlyCollection<long> albumIds)
    {
        ArgumentNullException.ThrowIfNull(albumIds);
        if (albumIds.Count == 0)
        {
            return;
        }

        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ResetArtworkCheckedSql;
        var idParameter = command.Parameters.Add("$id", SqliteType.Integer);
        foreach (var albumId in albumIds)
        {
            idParameter.Value = albumId;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static SqliteCommand CreateUpsertTrackCommand(SqliteConnection connection, SqliteTransaction transaction)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpsertTrackSql;

        command.Parameters.Add("$path", SqliteType.Text);
        command.Parameters.Add("$size", SqliteType.Integer);
        command.Parameters.Add("$modified_ticks", SqliteType.Integer);
        command.Parameters.Add("$album_key", SqliteType.Text);
        command.Parameters.Add("$title", SqliteType.Text);
        command.Parameters.Add("$artist", SqliteType.Text);
        command.Parameters.Add("$album_artist", SqliteType.Text);
        command.Parameters.Add("$album", SqliteType.Text);
        command.Parameters.Add("$disc_number", SqliteType.Integer);
        command.Parameters.Add("$track_number", SqliteType.Integer);
        command.Parameters.Add("$year", SqliteType.Integer);
        command.Parameters.Add("$genre", SqliteType.Text);
        command.Parameters.Add("$duration_ms", SqliteType.Integer);
        command.Parameters.Add("$format", SqliteType.Integer);
        command.Parameters.Add("$replaygain_track_db", SqliteType.Real);
        command.Parameters.Add("$replaygain_album_db", SqliteType.Real);
        return command;
    }

    private static void BindTrack(SqliteCommand command, Track track)
    {
        var parameters = command.Parameters;
        parameters["$path"].Value = track.Path;
        parameters["$size"].Value = track.SizeBytes;
        parameters["$modified_ticks"].Value = track.ModifiedUtc.Ticks;
        parameters["$album_key"].Value = track.AlbumKey;
        parameters["$title"].Value = track.Title;
        parameters["$artist"].Value = track.Artist;
        parameters["$album_artist"].Value = track.AlbumArtist;
        parameters["$album"].Value = track.Album;
        parameters["$disc_number"].Value = track.DiscNumber;
        parameters["$track_number"].Value = track.TrackNumber;
        parameters["$year"].Value = track.Year;
        parameters["$genre"].Value = track.Genre;
        parameters["$duration_ms"].Value = (long)track.Duration.TotalMilliseconds;
        parameters["$format"].Value = (int)track.Format;
        parameters["$replaygain_track_db"].Value = (object?)track.ReplayGainTrackDb ?? DBNull.Value;
        parameters["$replaygain_album_db"].Value = (object?)track.ReplayGainAlbumDb ?? DBNull.Value;
    }

    // Column order matches SelectAlbumTracksSql.
    private static Track ReadTrack(SqliteDataReader reader) => new()
    {
        Path = reader.GetString(0),
        SizeBytes = reader.GetInt64(1),
        ModifiedUtc = FromTicks(reader.GetInt64(2)),
        Title = reader.GetString(3),
        Artist = reader.GetString(4),
        AlbumArtist = reader.GetString(5),
        Album = reader.GetString(6),
        DiscNumber = reader.GetInt32(7),
        TrackNumber = reader.GetInt32(8),
        Year = reader.GetInt32(9),
        Genre = reader.GetString(10),
        Duration = TimeSpan.FromMilliseconds(reader.GetInt64(11)),
        ReplayGainTrackDb = reader.IsDBNull(12) ? null : reader.GetDouble(12),
        ReplayGainAlbumDb = reader.IsDBNull(13) ? null : reader.GetDouble(13),
        ArtistReading = reader.IsDBNull(14) ? null : reader.GetString(14),
        Format = (AudioFormats)reader.GetInt32(15),
    };

    private static DateTime FromTicks(long ticks) => new(ticks, DateTimeKind.Utc);
}
