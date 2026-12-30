using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;
using Sabtunes.Infrastructure.Data;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// Steps that change what is already in a library.
/// </summary>
public sealed class DatabaseMigratorTests
{
    [Fact]
    public void Migrate_LibraryFromBeforeSeeThroughThumbnails_ChecksAllCoversAgain()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        DatabaseMigrator.Migrate(connection);
        Run(connection, """
            INSERT INTO albums (key, album_artist, title, year, track_count, cover_track_path, source_modified_ticks, artwork_checked_ticks, date_added_ticks)
            VALUES ('a', 'A', 'A', 2000, 1, 'a.mp3', 5, 5, 5);
            PRAGMA user_version = 13;
            """);

        DatabaseMigrator.Migrate(connection);

        Assert.Equal(1L, Run(connection, "SELECT COUNT(*) FROM albums WHERE artwork_checked_ticks IS NULL;"));
    }

    [SuppressMessage("Security", "CA2100", Justification = "Only the constants above.")]
    private static object? Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
