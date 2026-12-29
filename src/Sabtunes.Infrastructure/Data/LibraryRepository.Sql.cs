namespace Sabtunes.Infrastructure.Data;

internal sealed partial class LibraryRepository
{
    // Tracks from before formats were kept have none. Their size then matches no file, so the next scan reads them again.
    private const string SelectFileStampsSql =
        "SELECT path, CASE WHEN format IS NULL THEN -1 ELSE size END, modified_ticks FROM tracks;";

    private const string UpsertTrackSql = """
        INSERT INTO tracks (
            path, size, modified_ticks, album_key, title, artist, album_artist, album,
            disc_number, track_number, year, genre, duration_ms, format, replaygain_track_db, replaygain_album_db)
        VALUES (
            $path, $size, $modified_ticks, $album_key, $title, $artist, $album_artist, $album,
            $disc_number, $track_number, $year, $genre, $duration_ms, $format, $replaygain_track_db, $replaygain_album_db)
        ON CONFLICT (path) DO UPDATE SET
            size = excluded.size,
            modified_ticks = excluded.modified_ticks,
            album_key = excluded.album_key,
            title = excluded.title,
            artist = excluded.artist,
            album_artist = excluded.album_artist,
            album = excluded.album,
            disc_number = excluded.disc_number,
            track_number = excluded.track_number,
            year = excluded.year,
            genre = excluded.genre,
            duration_ms = excluded.duration_ms,
            format = excluded.format,
            replaygain_track_db = excluded.replaygain_track_db,
            replaygain_album_db = excluded.replaygain_album_db;
        """;

    private const string DeleteTrackSql = "DELETE FROM tracks WHERE path = $path;";

    // One row per album key: display values and cover track come from the album's first track
    // (lowest disc, then track number); year and modification time are the album-wide maximum.
    // Every format is a bit of its own, so the sum of the different ones is all of them.
    // A new album is as old as its oldest track: it can be an old one under a corrected name.
    private const string RebuildAlbumsSql = """
        UPDATE tracks SET date_added_ticks = $now_ticks WHERE date_added_ticks IS NULL;

        WITH ranked AS (
            SELECT
                album_key,
                album_artist,
                album,
                path,
                ROW_NUMBER() OVER (PARTITION BY album_key ORDER BY disc_number, track_number, path) AS album_rank,
                MAX(year) OVER (PARTITION BY album_key) AS album_year,
                COUNT(*) OVER (PARTITION BY album_key) AS track_count,
                MAX(modified_ticks) OVER (PARTITION BY album_key) AS source_modified_ticks,
                MIN(date_added_ticks) OVER (PARTITION BY album_key) AS date_added_ticks
            FROM tracks
        )
        INSERT INTO albums (key, album_artist, title, year, track_count, cover_track_path, source_modified_ticks, date_added_ticks, formats)
        SELECT album_key, album_artist, album, album_year, track_count, path, source_modified_ticks, date_added_ticks,
               (SELECT COALESCE(SUM(DISTINCT format), 0) FROM tracks WHERE tracks.album_key = ranked.album_key)
        FROM ranked
        WHERE album_rank = 1
        ON CONFLICT (key) DO UPDATE SET
            album_artist = excluded.album_artist,
            title = excluded.title,
            year = excluded.year,
            track_count = excluded.track_count,
            cover_track_path = excluded.cover_track_path,
            source_modified_ticks = excluded.source_modified_ticks,
            formats = excluded.formats;

        DELETE FROM albums WHERE key NOT IN (SELECT album_key FROM tracks);
        """;

    private const string SelectAlbumsSql = """
        SELECT id, key, album_artist, title, year, track_count, date_added_ticks, reading, formats
        FROM albums
        LEFT JOIN artist_readings ON artist = album_artist
        ORDER BY album_artist COLLATE NOCASE, year, title COLLATE NOCASE;
        """;

    // One row per album: every track's title and artist, one per line.
    private const string SelectAlbumTrackTextSql = """
        SELECT a.id, group_concat(t.title || char(10) || t.artist, char(10))
        FROM tracks t
        JOIN albums a ON a.key = t.album_key
        GROUP BY a.id;
        """;

    private const string SelectAlbumIdsByTrackArtistSql = """
        SELECT DISTINCT a.id
        FROM tracks t
        JOIN albums a ON a.key = t.album_key
        WHERE t.artist = $artist COLLATE NOCASE;
        """;

    private const string SelectAlbumTracksSql = """
        SELECT t.path, t.size, t.modified_ticks, t.title, t.artist, t.album_artist, t.album,
               t.disc_number, t.track_number, t.year, t.genre, t.duration_ms,
               t.replaygain_track_db, t.replaygain_album_db, r.reading, COALESCE(t.format, 0)
        FROM tracks t
        JOIN albums a ON a.key = t.album_key
        LEFT JOIN artist_readings r ON r.artist = t.artist
        WHERE a.id = $album_id
        ORDER BY t.disc_number, t.track_number, t.path;
        """;

    // json_each takes the whole path list as one parameter; the comparison uses the column's NOCASE collation.
    private const string SelectTracksByPathSql = """
        SELECT path, size, modified_ticks, title, tracks.artist, album_artist, album,
               disc_number, track_number, year, genre, duration_ms,
               replaygain_track_db, replaygain_album_db, reading, COALESCE(format, 0)
        FROM tracks
        LEFT JOIN artist_readings ON artist_readings.artist = tracks.artist
        WHERE path IN (SELECT value FROM json_each($paths));
        """;

    private const string SelectAllTracksSql = """
        SELECT path, size, modified_ticks, title, tracks.artist, album_artist, album,
               disc_number, track_number, year, genre, duration_ms,
               replaygain_track_db, replaygain_album_db, reading, COALESCE(format, 0)
        FROM tracks
        LEFT JOIN artist_readings ON artist_readings.artist = tracks.artist;
        """;

    private const string SelectAlbumsNeedingArtworkSql = """
        SELECT id, key, cover_track_path, source_modified_ticks
        FROM albums
        WHERE artwork_checked_ticks IS NULL OR artwork_checked_ticks <> source_modified_ticks;
        """;

    private const string MarkArtworkCheckedSql =
        "UPDATE albums SET artwork_checked_ticks = $ticks WHERE id = $id;";

    private const string ResetArtworkCheckedSql =
        "UPDATE albums SET artwork_checked_ticks = NULL WHERE id = $id;";
}
