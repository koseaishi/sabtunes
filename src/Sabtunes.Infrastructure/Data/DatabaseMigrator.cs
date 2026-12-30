using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// Brings the schema up to date using <c>PRAGMA user_version</c> and numbered migrations.
/// </summary>
internal static class DatabaseMigrator
{
    // Index i holds the script that moves the schema from version i to i + 1. Never edit a shipped entry.
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE tracks (
            id                  INTEGER PRIMARY KEY,
            path                TEXT    NOT NULL UNIQUE COLLATE NOCASE,
            size                INTEGER NOT NULL,
            modified_ticks      INTEGER NOT NULL,
            album_key           TEXT    NOT NULL,
            title               TEXT    NOT NULL,
            artist              TEXT    NOT NULL,
            album_artist        TEXT    NOT NULL,
            album               TEXT    NOT NULL,
            disc_number         INTEGER NOT NULL,
            track_number        INTEGER NOT NULL,
            year                INTEGER NOT NULL,
            genre               TEXT    NOT NULL,
            duration_ms         INTEGER NOT NULL,
            replaygain_track_db REAL,
            replaygain_album_db REAL
        );

        CREATE INDEX ix_tracks_album_key ON tracks (album_key);

        CREATE TABLE albums (
            id                    INTEGER PRIMARY KEY,
            key                   TEXT    NOT NULL UNIQUE,
            album_artist          TEXT    NOT NULL,
            title                 TEXT    NOT NULL,
            year                  INTEGER NOT NULL,
            track_count           INTEGER NOT NULL,
            cover_track_path      TEXT    NOT NULL,
            source_modified_ticks INTEGER NOT NULL,
            artwork_checked_ticks INTEGER,
            date_added_ticks      INTEGER NOT NULL
        );

        CREATE INDEX ix_albums_sort ON albums (album_artist COLLATE NOCASE, year, title COLLATE NOCASE);
        """,

        // 1 -> 2: playlists, and play counts kept apart from tracks so rescans never reset them.
        """
        CREATE TABLE playlists (
            id         INTEGER PRIMARY KEY,
            name       TEXT    NOT NULL,
            sort_order INTEGER NOT NULL,
            rule_json  TEXT
        );

        CREATE TABLE playlist_entries (
            playlist_id INTEGER NOT NULL REFERENCES playlists (id) ON DELETE CASCADE,
            position    INTEGER NOT NULL,
            path        TEXT    NOT NULL,
            PRIMARY KEY (playlist_id, position)
        );

        CREATE TABLE play_stats (
            path              TEXT    NOT NULL PRIMARY KEY COLLATE NOCASE,
            play_count        INTEGER NOT NULL,
            last_played_ticks INTEGER NOT NULL
        );
        """,

        // 2 -> 3: covers chosen by hand, per track folder, so the music folders themselves are never changed.
        """
        CREATE TABLE cover_overrides (
            folder     TEXT NOT NULL PRIMARY KEY COLLATE NOCASE,
            image_path TEXT NOT NULL
        );
        """,

        // 3 -> 4: when each track was added, so an album whose title or artist is corrected keeps its date.
        """
        ALTER TABLE tracks ADD COLUMN date_added_ticks INTEGER;

        UPDATE tracks SET date_added_ticks = (SELECT date_added_ticks FROM albums WHERE key = album_key);
        """,

        // 4 -> 5: plays waiting to be sent to Last.fm.
        """
        CREATE TABLE pending_scrobbles (
            id            INTEGER PRIMARY KEY,
            artist        TEXT NOT NULL,
            title         TEXT NOT NULL,
            album         TEXT NOT NULL,
            album_artist  TEXT NOT NULL,
            track_number  INTEGER NOT NULL,
            duration_ms   INTEGER NOT NULL,
            started_ticks INTEGER NOT NULL
        );
        """,

        // 5 -> 6: a picture the user chose for a playlist.
        "ALTER TABLE playlists ADD COLUMN picture_path TEXT;",

        // 6 -> 7: how artists' names in kanji are read, to sort them by sound.
        """
        CREATE TABLE artist_readings (
            artist  TEXT NOT NULL PRIMARY KEY,
            reading TEXT NOT NULL
        );
        """,

        // 7 -> 8: liked and rated songs, and what songs sound like. A sound is null when there is nothing to hear.
        """
        CREATE TABLE song_ratings (
            path        TEXT    NOT NULL PRIMARY KEY COLLATE NOCASE,
            liked_ticks INTEGER,
            stars       INTEGER NOT NULL
        );

        CREATE TABLE song_sounds (
            path           TEXT    NOT NULL PRIMARY KEY COLLATE NOCASE,
            size           INTEGER NOT NULL,
            modified_ticks INTEGER NOT NULL,
            loudness       REAL,
            brightness     REAL,
            pulse          REAL,
            major          REAL
        );
        """,

        // 8 -> 9: what the tag model heard, one half-precision number for each tag it knows, and what the user changed.
        """
        ALTER TABLE song_sounds ADD COLUMN tag_scores BLOB;

        CREATE TABLE song_tag_edits (
            path     TEXT    NOT NULL COLLATE NOCASE,
            tag      TEXT    NOT NULL COLLATE NOCASE,
            is_added INTEGER NOT NULL,
            PRIMARY KEY (path, tag)
        );
        """,

        // 9 -> 10: songs the user took out of an auto-playlist.
        """
        CREATE TABLE playlist_removed_songs (
            playlist_id INTEGER NOT NULL REFERENCES playlists (id) ON DELETE CASCADE,
            path        TEXT    NOT NULL COLLATE NOCASE,
            PRIMARY KEY (playlist_id, path)
        );
        """,

        // 10 -> 11: which playlist is the list of songs still to listen to.
        "ALTER TABLE playlists ADD COLUMN is_to_listen INTEGER NOT NULL DEFAULT 0;",

        // 11 -> 12: the songs to listen to are no playlist any more, and remember whether they were played.
        """
        CREATE TABLE songs_to_listen (
            path      TEXT    NOT NULL PRIMARY KEY COLLATE NOCASE,
            is_played INTEGER NOT NULL
        );

        INSERT OR IGNORE INTO songs_to_listen (path, is_played)
        SELECT path, 0 FROM playlist_entries WHERE playlist_id IN (SELECT id FROM playlists WHERE is_to_listen = 1);

        DELETE FROM playlist_entries WHERE playlist_id IN (SELECT id FROM playlists WHERE is_to_listen = 1);
        DELETE FROM playlists WHERE is_to_listen = 1;
        ALTER TABLE playlists DROP COLUMN is_to_listen;
        """,

        // 12 -> 13: file formats. A track without one is read again by the next scan.
        """
        ALTER TABLE tracks ADD COLUMN format INTEGER;
        ALTER TABLE albums ADD COLUMN formats INTEGER NOT NULL DEFAULT 0;
        """,

        // 13 -> 14: thumbnails lost what was see-through in a cover. The next start makes them all once more.
        "UPDATE albums SET artwork_checked_ticks = NULL;",
    ];

    public static void Migrate(SqliteConnection connection)
    {
        // journal_mode cannot change inside a transaction; WAL persists in the file once set.
        Execute(connection, "PRAGMA journal_mode = WAL;");

        var version = ReadUserVersion(connection);
        for (var next = version; next < Migrations.Length; next++)
        {
            using var transaction = connection.BeginTransaction();
            Execute(connection, Migrations[next], transaction);
            Execute(connection, $"PRAGMA user_version = {next + 1};", transaction);
            transaction.Commit();
        }
    }

    private static long ReadUserVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    [SuppressMessage("Security", "CA2100", Justification = "Constants, and a version number of our own: a PRAGMA takes no parameters.")]
    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
