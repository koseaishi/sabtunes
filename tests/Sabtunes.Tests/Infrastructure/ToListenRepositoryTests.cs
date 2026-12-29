using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Data;

namespace Sabtunes.Tests.Infrastructure;

public sealed class ToListenRepositoryTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly SqliteConnectionFactory _connections;
    private readonly ToListenRepository _songs;

    public ToListenRepositoryTests()
    {
        _connections = new SqliteConnectionFactory(new StoragePaths(_directory.Path));
        new LibraryRepository(_connections).Initialize();
        _songs = new ToListenRepository(_connections);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Songs_AreMarkedSavedAgainAndRemoved_WhateverTheCaseOfTheirPath()
    {
        _songs.Save(["a", "b"]);

        Assert.True(_songs.MarkPlayed("A"));
        Assert.False(_songs.MarkPlayed("a"));
        Assert.False(_songs.MarkPlayed("elsewhere"));
        Assert.Equal([("a", true), ("b", false)], Stored());

        _songs.Save(["A"]);
        Assert.Equal([("a", false), ("b", false)], Stored());

        _songs.Remove(["A"]);
        Assert.Equal([("b", false)], Stored());
    }

    [Fact]
    public void SongsFromWhenTheyWereAPlaylist_AreKept()
    {
        // The database as version 11 left it.
        using (var connection = _connections.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                ALTER TABLE tracks DROP COLUMN format;
                ALTER TABLE albums DROP COLUMN formats;
                DROP TABLE songs_to_listen;
                ALTER TABLE playlists ADD COLUMN is_to_listen INTEGER NOT NULL DEFAULT 0;
                INSERT INTO playlists (id, name, sort_order, is_to_listen) VALUES (1, 'To listen', 1, 1), (2, 'Mine', 2, 0);
                INSERT INTO playlist_entries (playlist_id, position, path) VALUES (1, 0, 'a'), (1, 1, 'b'), (2, 0, 'c');
                PRAGMA user_version = 11;
                """;
            command.ExecuteNonQuery();
        }

        new LibraryRepository(_connections).Initialize();

        Assert.Equal([("a", false), ("b", false)], Stored());
        var playlists = new PlaylistRepository(_connections);
        var mine = Assert.Single(playlists.GetPlaylists());
        Assert.Equal("Mine", mine.Name);
        Assert.Equal(["c"], playlists.GetEntryPaths(mine.Id));
    }

    private IEnumerable<(string Path, bool IsPlayed)> Stored() =>
        _songs.GetSongs().Select(song => (song.Key, song.Value)).OrderBy(song => song.Key);
}
